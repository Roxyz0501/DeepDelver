using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Game.DutyState;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace DeepDelver;

public sealed class Plugin : IDalamudPlugin
{
    private readonly IDalamudPluginInterface host;
    private readonly ICommandManager commands;
    private readonly IFramework framework;
    private readonly IClientState client;
    private readonly IChatGui chat;
    private readonly IDutyState duty;
    private readonly IObjectTable objects;
    private readonly ITargetManager target;
    private readonly IDataManager data;
    private readonly IPluginLog log;
    private readonly Fonts fonts;
    private readonly CommandInfo command;
    private readonly Storage storage;
    private readonly Live live;
    private readonly Panel panel;
    private readonly CancellationTokenRegistration shutdown, unload;
    private readonly object gate = new();
    private volatile bool stopping;
    private bool disposed, failureNotified, recoveryNotified;
    private int readErrors, drawErrors, positionErrors;
    private long nextRead, nextDraw, nextPositions, outsideSince;
    private uint territory;
    private int Lang => Storage.LanguageIndex(storage.Config.Language);
    private string T(string key) => Loc.Get(Lang, key);

    public Plugin(IDalamudPluginInterface pi, ICommandManager commands, IFramework framework,
        IClientState client, IChatGui chat, IGameLifecycle lifetime, IPluginLog log, ICondition condition,
        IDutyState duty, IObjectTable objects, ITargetManager target, IDataManager data, IGameInventory inventory,
        IGameGui gui)
    {
        this.host = pi;
        this.commands = commands;
        this.framework = framework;
        this.client = client;
        this.chat = chat;
        this.duty = duty;
        this.objects = objects;
        this.target = target;
        this.data = data;
        this.log = log;
        live = new(condition, data);
        storage = new(pi.GetPluginConfigDirectory(), client.ClientLanguage.ToString(), pi.UiLanguage);
        fonts = new(pi.UiBuilder.FontAtlas);
        command = new CommandInfo(Command) { HelpMessage = T("Command") };
        panel = new Panel(storage, live, () => command.HelpMessage = T("Command"),
            bags => bags.Refresh(inventory, data, client.IsLoggedIn), gui.WorldToScreen);
        if (!commands.AddHandler(CommandCatalog.Root, command))
        {
            fonts.Dispose();
            storage.Dispose();
            throw new InvalidOperationException($"Command {CommandCatalog.Root} already registered.");
        }
        framework.Update += Update;
        client.Logout += Logout;
        duty.DutyCompleted += Clear;
        pi.UiBuilder.Draw += Draw;
        pi.UiBuilder.OpenMainUi += Open;
        pi.UiBuilder.OpenConfigUi += OpenSettings;
        shutdown = lifetime.GameShuttingDownToken.Register(Shutdown);
        unload = lifetime.DalamudUnloadingToken.Register(Shutdown);
    }

    private void Open()
    {
        readErrors = drawErrors = positionErrors = 0;
        nextRead = nextDraw = 0;
        panel.Open = true;
    }

    private void OpenSettings() { Open(); panel.SettingsRequested = true; }

    private void Command(string name, string args)
    {
        var action = args.Trim().ToLowerInvariant();
        switch (action)
        {
            case CommandCatalog.Hud:
                storage.Config.AutoHud = !storage.Config.AutoHud;
                storage.Changed();
                return;
            case CommandCatalog.Mark:
            case CommandCatalog.Undo:
                if (!panel.Ready) { chat.Print(T("Wait"), "Deep Delver"); return; }
                if (action == CommandCatalog.Mark) panel.Survey.Mark();
                else panel.Survey.Undo();
                chat.Print($"{T("Marked")}  {panel.Survey.Marks.Count}", "Deep Delver");
                return;
            case CommandCatalog.Config: OpenSettings(); return;
        }
        if (panel.Open && readErrors < 3 && drawErrors < 3 && positionErrors < 3) panel.Open = false;
        else Open();
    }

    private void Clear(IDutyStateEventArgs e)
    {
        lock (gate)
            if (!stopping && panel.Trip.Active && territory == e.TerritoryType.RowId) Finish(true);
    }

    private void Finish(bool clear)
    {
        if (panel.Trip.Finish(clear) is { } run) storage.Record(run);
    }

    private void Exit()
    {
        Finish(false);
        panel.Reset();
        outsideSince = 0;
        territory = 0;
    }

    private void Logout(int type, int code)
    {
        lock (gate)
        {
            if (stopping) return;
            Exit();
            panel.Logout();
            storage.Flush();
        }
    }

    private void Update(IFramework sender)
    {
        var now = Environment.TickCount64;
        if (stopping) return;
        if (now < nextRead)
        {
            if (positionErrors >= 3 || now < nextPositions || !panel.Ready || panel.Survey.Dangers.Count == 0 ||
                !storage.Config.AutoHud || !storage.Config.ThreatMarkers || panel.Trip.Completed) return;
            lock (gate)
            {
                if (stopping) return;
                try
                {
                    if (!client.IsLoggedIn || !live.MapReady || client.TerritoryType != territory)
                    {
                        panel.Ready = false;
                        panel.Survey.Dangers.Clear();
                        return;
                    }
                    RefreshPositions(now);
                    positionErrors = 0;
                }
                catch (Exception e)
                {
                    panel.Survey.Dangers.Clear();
                    nextPositions = now + 3000;
                    Failure(ref positionErrors, e);
                }
            }
            return;
        }
        lock (gate)
        {
            if (stopping) return;
            nextRead = now + 500;
            storage.Tick();
            if (storage.Recovered && !recoveryNotified)
            {
                recoveryNotified = true;
                chat.Print(T("Restored"), "Deep Delver");
            }
            if (!storage.Failed) failureNotified = false;
            else if (!failureNotified)
            {
                failureNotified = true;
                log.Warning("Deep Delver storage: {Reason}", storage.Error ?? "Unknown");
                chat.Print(T("Failed"), "Deep Delver");
            }
            if (readErrors >= 3) return;
            try
            {
                Poll(now);
                if (panel.Ready && panel.Survey.Dangers.Count != 0) RefreshPositions(now);
                readErrors = 0;
            }
            catch (Exception e)
            {
                panel.Ready = false;
                nextRead = now + 3000;
                Failure(ref readErrors, e);
            }
        }
    }

    private void RefreshPositions(long now)
    {
        nextPositions = Math.Max(nextPositions, now + 34);
        panel.Survey.Dangers.Refresh(objects, storage.Config.ThreatMarkers);
    }

    private void Poll(long now)
    {
        panel.Ready = false;
        if (!client.IsLoggedIn || !live.InDungeon)
        {
            if (!panel.Trip.Active) return;
            if (outsideSince == 0) outsideSince = now;
            if (now - outsideSince >= 5000) Exit();
            return;
        }
        outsideSince = 0;
        nextRead = now + 200;
        var player = objects.LocalPlayer;
        if (player == null || !live.Read(player.EntityId)) return;
        if (panel.Trip.NewSet(live.Dungeon, live.Floor)) Exit();
        territory = client.TerritoryType;
        if (panel.Trip.Observe(live.Dungeon, live.Floor, player.IsDead, now, DateTimeOffset.UtcNow))
            panel.NewFloor();
        if (storage.Config.AutoHud || panel.Open)
            panel.Survey.Scan(objects, data, target, player, storage.Config);
        else
        {
            var pos = player.Position;
            panel.Survey.Move(new(pos.X, pos.Z), storage.Config.ShowTrail);
            panel.Survey.HideContacts();
        }
        panel.Ready = true;
    }

    private void Failure(ref int errors, Exception e)
    {
        if (++errors == 1) log.Warning("Deep Delver operation failed ({Type})", e.GetType().Name);
        if (errors == 3) chat.Print(T("Paused"), "Deep Delver");
    }

    private void Draw()
    {
        if (stopping || drawErrors >= 3 || (!panel.Open && !(panel.Ready && storage.Config.AutoHud)) ||
            Environment.TickCount64 < nextDraw) return;
        lock (gate)
        {
            if (stopping) return;
            try
            {
                var gameFont = ImGui.GetFont();
                using var font = fonts.Push(Lang);
                panel.Draw(gameFont);
                drawErrors = 0;
            }
            catch (Exception e)
            {
                nextDraw = Environment.TickCount64 + 2000;
                Failure(ref drawErrors, e);
            }
        }
    }

    private void Shutdown()
    {
        lock (gate)
        {
            if (stopping) return;
            stopping = true;
            framework.Update -= Update;
            client.Logout -= Logout;
            duty.DutyCompleted -= Clear;
            host.UiBuilder.Draw -= Draw;
            host.UiBuilder.OpenMainUi -= Open;
            host.UiBuilder.OpenConfigUi -= OpenSettings;
            commands.RemoveHandler(CommandCatalog.Root);
            Exit();
            storage.Dispose();
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        shutdown.Dispose();
        unload.Dispose();
        Shutdown();
        fonts.Dispose();
        disposed = true;
    }
}
