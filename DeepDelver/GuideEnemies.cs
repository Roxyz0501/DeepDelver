using System.Collections.Generic;
using System.Text;

namespace DeepDelver;

internal static partial class Guide
{
    private static readonly Dictionary<uint, string[]> Warnings = new();
    internal static string EnemyText { get; }
    internal static IEnumerable<uint> EnemyIds => Warnings.Keys;

    internal static string Enemy(uint nameId, int language) =>
        Warnings.TryGetValue(nameId, out var row) ? row[language is >= 0 and < 7 ? language : 1] : string.Empty;

    static Guide()
    {
        var glyphs = new StringBuilder();
        void Add(uint[] ids, string[] row)
        {
            foreach (var id in ids) Warnings.Add(id, row);
            foreach (var text in row) glyphs.Append(text);
        }

        Add([2566, 7392, 7393, 7394, 14264, 14265, 14266],
            [
                "「怨念」を中断。中断手段がなければ速攻。",
                "Interrupt the pox cast or kill it fast.",
                "Fluch unterbrechen oder schnell töten.",
                "Interrompez la malédiction ou tuez vite.",
                "저주 시전을 차단하거나 빨리 처치하세요.",
                "打断诅咒读条或迅速击杀。",
                "打斷詛咒詠唱或迅速擊殺。",
            ]);
        Add([4981, 5366],
            [
                "ファイナルスピア前に最優先で倒す。",
                "Kill first before Final Sting.",
                "Vor dem letzten Stich zuerst töten.",
                "À tuer avant la piqûre finale.",
                "마지막 일격 전에 먼저 처치하세요.",
                "优先击杀，别让它放出致命一击。",
                "優先擊殺，別讓牠放出致命一擊。",
            ]);
        Add([4990, 5375],
            [
                "長引くと自爆。単体に火力集中。",
                "Explodes if left alive. Focus it down.",
                "Explodiert nach einiger Zeit. Schnell töten.",
                "Explose si le combat dure. À éliminer en priorité.",
                "시간이 지나면 자폭합니다. 집중 공격하세요.",
                "拖久会自爆，集火击杀。",
                "拖久會自爆，集火擊殺。",
            ]);
        Add([5003, 5299, 5308, 5313, 5420, 7268, 7281, 7313, 12114, 12155, 12190, 14186],
            [
                "視線攻撃は背を向けて回避。",
                "Turn away for the gaze.",
                "Beim Blick abwenden.",
                "Tournez le dos au regard.",
                "시선 공격에 등을 돌리세요.",
                "视线攻击时背对敌人。",
                "視線攻擊時背對敵人。",
            ]);
        Add([5010],
            [
                "予兆なしの周囲攻撃。振り回しは離れる。",
                "No marker. Move out for the swing.",
                "Ohne Markierung. Beim Rundschlag weg.",
                "Pas de marqueur. Éloignez-vous du balayage.",
                "범위 표시가 없는 휘두르기는 멀리 피하세요.",
                "无提示的挥击，远离。",
                "無提示的揮擊，遠離。",
            ]);
        Add([5011],
            [
                "周囲に予兆なしの睡眠。離れて回避。",
                "Back off for sleep without a marker.",
                "Schlaf ohne Markierung. Abstand halten.",
                "Sommeil sans marqueur. Éloignez-vous.",
                "범위 표시 없는 수면 공격은 거리를 두세요.",
                "无提示的范围睡眠，远离。",
                "無提示的範圍睡眠，遠離。",
            ]);
        Add([5326, 5454],
            [
                "バナナで攻撃力倍増。強化が切れるまで釣らない。",
                "Banana doubles damage. Pull after it wears off.",
                "Banane verdoppelt Schaden. Erst danach angreifen.",
                "La banane double les dégâts. Attendez la fin de l’effet.",
                "바나나로 공격력이 두 배가 됩니다. 끝난 뒤 유인하세요.",
                "香蕉使伤害翻倍，等强化消失再拉。",
                "香蕉使傷害翻倍，等強化消失再拉。",
            ]);
        Add([5338],
            [
                "聴覚感知。近くは歩いて通過。",
                "Sound detection. Walk past.",
                "Reagiert auf Geräusche. Gehend passieren.",
                "Détection au bruit. Passez en marchant.",
                "소리 감지입니다. 걸어서 지나가세요.",
                "听觉感知，步行通过。",
                "聽覺感知，步行通過。",
            ]);
        Add([5344, 12138, 14130, 12228, 12229],
            [
                "前方扇を側面か背後で避ける。",
                "Dodge the frontal cone at its flank or rear.",
                "Dem Kegel seitlich oder hinten ausweichen.",
                "Évitez le cône de côté ou derrière.",
                "전방 부채꼴은 옆이나 뒤에서 피하세요.",
                "到侧面或背后躲前方扇形。",
                "到側面或背後躲前方扇形。",
            ]);
        Add([5415],
            [
                "ドーナツは足元。別の敵の円を重ねない。",
                "Get in for the ring. Keep other circles away.",
                "Beim Ring rein. Andere Kreise fernhalten.",
                "Entrez dans l’anneau. Éloignez les autres cercles.",
                "고리는 발밑으로 피하고 다른 원형 공격과 겹치지 마세요.",
                "环形进脚下，别让其他圆圈重叠。",
                "環形進腳下，別讓其他圓圈重疊。",
            ]);
        Add([5422],
            [
                "広範囲の恐怖は中断。非戦闘時も円範囲に注意。",
                "Interrupt the fear. Watch for circles even before pulling.",
                "Furcht unterbrechen. Schon vor Kampfbeginn Kreise meiden.",
                "Interrompez la peur. Surveillez les cercles même hors combat.",
                "공포를 차단하세요. 전투 전에도 원형 공격에 주의하세요.",
                "打断恐惧，未开战也要躲圆圈。",
                "打斷恐懼，未開戰也要躲圓圈。",
            ]);
        Add([5465, 7326],
            [
                "約30秒後に吸い込みと追撃。早めに倒す。",
                "Draw-in and follow-up after about 30s. Kill fast.",
                "Nach ca. 30 s Sog und Folgetreffer. Schnell töten.",
                "Aspiration et attaque après environ 30 s. Tuez vite.",
                "약 30초 뒤 끌어당기고 추가 공격합니다. 빨리 처치하세요.",
                "约30秒后吸入并追击，尽快击杀。",
                "約30秒後吸入並追擊，盡快擊殺。",
            ]);
        Add([5470, 7365, 12152, 12233],
            [
                "氷結の咆哮は離れる。雷電の咆哮は足元。",
                "Ram’s Voice out. Dragon’s Voice in.",
                "Widderstimme raus, Drachenstimme rein.",
                "Cri du bélier au loin, cri du dragon au contact.",
                "빙결의 포효는 밖으로, 뇌전의 포효는 안으로.",
                "寒冰咆哮远离，雷电咆哮贴近。",
                "寒冰咆哮遠離，雷電咆哮貼近。",
            ]);
        Add([5473],
            [
                "即死の前方扇。無敵に頼らず背後へ。",
                "Death cone. Get behind even with invulnerability.",
                "Todeskegel. Auch mit Unverwundbarkeit dahinter.",
                "Cône mortel. Passez derrière même sous invulnérabilité.",
                "즉사 부채꼴입니다. 무적 상태여도 뒤로 가세요.",
                "前方即死扇形，无敌也要绕背。",
                "前方即死扇形，無敵也要繞背。",
            ]);
        Add([7272, 7273],
            [
                "強打の詠唱中に距離を取る。",
                "Outrange the heavy hit during the cast.",
                "Während des schweren Angriffs außer Reichweite gehen.",
                "Éloignez-vous pendant l’incantation de la frappe lourde.",
                "강타 시전 중 사거리 밖으로 이동하세요.",
                "重击读条时跑出射程。",
                "重擊詠唱時跑出射程。",
            ]);
        Add([7286],
            [
                "約25秒後の大技は中断か速攻で対処。",
                "Interrupt or kill before the attack at about 25s.",
                "Nach etwa 25 s unterbrechen oder vorher töten.",
                "Interrompez vers 25 s ou tuez avant.",
                "약 25초 뒤 큰 공격을 차단하거나 먼저 처치하세요.",
                "约25秒后出大招，打断或提前击杀。",
                "約25秒後出大招，打斷或提前擊殺。",
            ]);
        Add([7304],
            [
                "残り20%か約25秒で自爆。壁で射線を切る。",
                "At 20% or about 25s, hide behind a wall for the blast.",
                "Bei 20 % oder etwa 25 s vor der Explosion hinter eine Wand.",
                "À 20 % ou vers 25 s, abritez-vous derrière un mur.",
                "20% 또는 약 25초에 자폭하니 벽 뒤로 숨으세요.",
                "20%或约25秒时自爆，躲到墙后。",
                "20%或約25秒時自爆，躲到牆後。",
            ]);
        Add([7312],
            [
                "予兆なしの前方扇2連。2発目まで背後へ。",
                "Two frontal cones without markers. Stay behind.",
                "Zwei Kegel ohne Markierung. Dahinter bleiben.",
                "Deux cônes sans marqueur. Restez derrière.",
                "표시 없는 전방 부채꼴 2회입니다. 뒤에 머무세요.",
                "无提示前方扇形两连，留在背后。",
                "無提示前方扇形兩連，留在背後。",
            ]);
        Add([7336, 7369],
            [
                "非戦闘時も足元への円攻撃に注意。",
                "Watch for circles at your feet even out of combat.",
                "Auch außerhalb des Kampfs Kreise unter dir meiden.",
                "Surveillez les cercles à vos pieds même hors combat.",
                "전투 전에도 발밑 원형 공격을 조심하세요.",
                "未开战也要躲脚下圆圈。",
                "未開戰也要躲腳下圓圈。",
            ]);
        Add([7338],
            [
                "直線の直後に円。1発目で止まらない。",
                "Circle follows line. Keep moving after the first hit.",
                "Kreis nach Linie. Nach dem ersten Treffer weiterlaufen.",
                "Cercle après la ligne. Continuez à bouger.",
                "직선 직후 원형 공격입니다. 계속 이동하세요.",
                "直线后紧接圆形，别停步。",
                "直線後緊接圓形，別停步。",
            ]);
        Add([7357],
            [
                "非戦闘時も範囲攻撃。吸い込み後も正面を避ける。",
                "Attacks even outside combat. Avoid the front after the pull-in.",
                "Greift auch vor Kampfbeginn an. Nach dem Sog die Front meiden.",
                "Frappe même hors combat. Après l’aspiration, évitez la face.",
                "전투 전에도 공격합니다. 끌어당긴 뒤 정면을 피하세요.",
                "未开战也会攻击，吸入后避开正面。",
                "未開戰也會攻擊，吸入後避開正面。",
            ]);
        Add([7368],
            [
                "視線は背を向ける。豚になると捕食で即死。",
                "Turn away. Being turned into a pig makes Devour lethal.",
                "Abwenden. Als Schwein wirst du tödlich verschlungen.",
                "Tournez le dos. Changé en cochon, vous serez dévoré.",
                "등을 돌리세요. 돼지가 되면 포식에 즉사합니다.",
                "背对视线，变猪后会被吞食秒杀。",
                "背對視線，變豬後會被吞食秒殺。",
            ]);
        Add([7371, 7390],
            [
                "直線は横へ。周囲攻撃は敵から離れて回避。",
                "Sidestep the line. Back off for the circular attack.",
                "Linie seitlich meiden. Beim Kreis weg.",
                "Décalez-vous pour la ligne, reculez pour le cercle.",
                "직선은 옆으로, 원형은 멀리 피하세요.",
                "直线横移，圆形远离。",
                "直線橫移，圓形遠離。",
            ]);
        Add([7382],
            [
                "円に当たるとHP1。中断か壁で射線を切る。",
                "Circle drops HP to 1. Interrupt or break line of sight.",
                "Kreis senkt LP auf 1. Unterbrechen oder hinter eine Wand.",
                "Le cercle laisse 1 PV. Interrompez ou abritez-vous.",
                "원에 맞으면 체력이 1이 됩니다. 차단하거나 벽 뒤로 가세요.",
                "圆圈命中后只剩1点血。打断或躲墙后。",
                "圓圈命中後只剩1點血。打斷或躲牆後。",
            ]);
        Add([7388, 12150, 12234],
            [
                "スワイプは背後、スイングは離れる。",
                "Swipe behind, Swing out.",
                "Beim Hieb dahinter, beim Rundschlag weg.",
                "Fauchage dans le dos, balayage au loin.",
                "후려치기는 뒤로, 휘두르기는 멀리 피하세요.",
                "横扫绕背，回旋远离。",
                "橫掃繞背，迴旋遠離。",
            ]);
        Add([12109],
            [
                "残り40%でメテオ。倒し切るか壁で射線を切る。",
                "Meteor at 40%. Finish it or hide behind a wall.",
                "Meteor bei 40 %. Töten oder hinter eine Wand.",
                "Météore à 40 %. Achevez-le ou abritez-vous derrière un mur.",
                "40%에 운석이 옵니다. 처치하거나 벽 뒤로 숨으세요.",
                "40%放陨石，击杀或躲墙后。",
                "40%放隕石，擊殺或躲牆後。",
            ]);
        Add([12110, 14168],
            [
                "大きな円。床の予兆を待たずに離れる。",
                "Large circle. Move out before the marker.",
                "Großer Kreis. Vor der Markierung raus.",
                "Grand cercle. Éloignez-vous avant le marquage.",
                "큰 원형입니다. 표시 전에 멀리 가세요.",
                "大圆形，别等地面提示就远离。",
                "大圓形，別等地面提示就遠離。",
            ]);
        Add([12146],
            [
                "縮小後の追撃で即死。詠唱中に離れる。",
                "Follow-up kills shrunken players. Back off during the cast.",
                "Folgetreffer tötet Geschrumpfte. Beim Zaubern weg.",
                "La suite tue si vous rétrécissez. Reculez pendant l’incantation.",
                "작아지면 다음 공격에 즉사합니다. 시전 중 멀리 가세요.",
                "缩小后追击致死，读条时远离。",
                "縮小後追擊致死，詠唱時遠離。",
            ]);
        Add([12180, 12223, 14195],
            [
                "死亡時に爆発。倒した場所からすぐ離れる。",
                "Explodes on death. Leave the body immediately.",
                "Explosion nach Tod. Sofort weg vom Körper.",
                "Explose à sa mort. Éloignez-vous aussitôt.",
                "죽으면 폭발합니다. 즉시 시체에서 멀어지세요.",
                "死后爆炸，立即远离尸体。",
                "死後爆炸，立即遠離屍體。",
            ]);
        Add([12183, 12185, 14169],
            [
                "反射中の物理攻撃は即死。AAも止めて強化が切れるまで待つ。",
                "Lethal physical reflect. Stop even auto-attacks until the buff ends.",
                "Tödliche physische Reflexion. Auch automatische Angriffe bis zum Ende stoppen.",
                "Renvoi physique mortel. Arrêtez même les attaques auto jusqu’à la fin.",
                "물리 반사에 즉사합니다. 효과가 끝날 때까지 자동 공격도 멈추세요.",
                "物理反伤致死。强化结束前连自动攻击也要停。",
                "物理反傷致死。強化結束前連自動攻擊也要停。",
            ]);
        Add([12193],
            [
                "遠くにいるとドーナツ攻撃。足元へ。",
                "Distance triggers a ring. Move close.",
                "Distanz löst Ring aus. Nah ran.",
                "À distance, il lance un anneau. Approchez.",
                "멀리 있으면 고리 공격이 옵니다. 가까이 가세요.",
                "远处会触发环形，贴近。",
                "遠處會觸發環形，貼近。",
            ]);
        Add([12194],
            [
                "腕が上がれば背後、尾が上がれば正面。予兆なし。",
                "Arm up, get behind. Tail up, get in front. No markers.",
                "Arm oben nach hinten, Schwanz oben nach vorne. Ohne Markierung.",
                "Patte levée, derrière. Queue levée, devant. Sans marqueur.",
                "팔을 들면 뒤로, 꼬리를 들면 앞으로 가세요. 범위 표시는 없습니다.",
                "抬手绕背，抬尾去正面。没有提示。",
                "抬手繞背，抬尾去正面。沒有提示。",
            ]);
        Add([12218],
            [
                "非戦闘時も石化視線。背を向ける。",
                "Petrifying gaze even out of combat. Turn away.",
                "Versteinernder Blick auch vor Kampfbeginn. Abwenden.",
                "Regard pétrifiant même hors combat. Tournez le dos.",
                "전투 전에도 석화 시선 공격을 합니다. 등을 돌리세요.",
                "未开战也会石化，背对视线。",
                "未開戰也會石化，背對視線。",
            ]);
        Add([12224],
            [
                "高圧電流を中断。リングは足元へ。",
                "Interrupt High Voltage. For the ring, get in.",
                "Hochspannung unterbrechen. Beim Ring rein.",
                "Interrompez la haute tension. Entrez dans l’anneau.",
                "고압 전류를 차단하세요. 고리는 발밑으로 피하세요.",
                "打断高压电流，环形贴近。",
                "打斷高壓電流，環形貼近。",
            ]);
        Add([12225],
            [
                "前方270度攻撃。真後ろに回る。",
                "270° frontal sweep. Get directly behind.",
                "270° nach vorne. Direkt dahinter gehen.",
                "Balayage frontal de 270°. Passez juste derrière.",
                "전방 270도 공격입니다. 바로 뒤로 가세요.",
                "前方270度攻击，到正后方。",
                "前方270度攻擊，到正後方。",
            ]);
        Add([12227, 12230],
            [
                "非戦闘時にも特大円。早めに距離を取る。",
                "Huge circle even before pulling. Keep far away.",
                "Riesiger Kreis auch vor Kampfbeginn. Weit weg bleiben.",
                "Cercle immense même hors combat. Gardez vos distances.",
                "전투 전에도 아주 큰 원형 공격이 옵니다. 멀리 떨어지세요.",
                "未开战也有超大圆形，提前远离。",
                "未開戰也有超大圓形，提前遠離。",
            ]);
        Add([14137],
            [
                "HP25%未満で即死の危険。早めに回復。",
                "Instant death risk below 25% HP. Heal early.",
                "Unter 25 % LP droht sofortiger Tod. Früh heilen.",
                "Mort possible sous 25 % des PV. Soignez tôt.",
                "체력이 25% 미만이면 즉사 위험이 있습니다. 일찍 회복하세요.",
                "血量低于25%可能即死，提前回血。",
                "血量低於25%可能即死，提前補血。",
            ]);
        Add([14141],
            [
                "敵HP25%未満で大技。倒すか壁に隠れる。",
                "Big hit below 25% enemy HP. Finish or use a wall.",
                "Unter 25 % starker Treffer. Töten oder hinter eine Wand.",
                "Grosse attaque sous 25 %. Achevez ou abritez-vous.",
                "적 체력 25% 미만에 큰 공격이 옵니다. 처치하거나 벽 뒤로 가세요.",
                "敌人低于25%出大招，击杀或躲墙后。",
                "敵人低於25%出大招，擊殺或躲牆後。",
            ]);
        Add([14155, 14204],
            [
                "前方攻撃の直後に背面扇。側面へ逃げる。",
                "Rear cone follows the frontal hit. Dodge to a flank.",
                "Nach vorne folgt Kegel nach hinten. Zur Seite gehen.",
                "Cône arrière après la frappe frontale. Décalez-vous.",
                "정면 공격 직후 후방 부채꼴입니다. 옆으로 가세요.",
                "正面攻击后紧接背后扇形，去侧面。",
                "正面攻擊後緊接背後扇形，去側面。",
            ]);
        Add([14167],
            [
                "予兆なしの半ドーナツ。足元か背後へ。",
                "Half ring without warning. Get under or behind it.",
                "Halber Ring ohne Warnung. Darunter oder dahinter.",
                "Demi-anneau sans préavis. Passez dessous ou derrière.",
                "표시 없는 반원 고리입니다. 발밑이나 뒤로 가세요.",
                "无提示半环形，进脚下或绕背。",
                "無提示半環形，進腳下或繞背。",
            ]);
        Add([14180],
            [
                "敵HP15%未満の一撃は致命的。スタンか速攻。",
                "Lethal sting below 15%. Stun or finish fast.",
                "Tödlicher Stich unter 15 %. Betäuben oder töten.",
                "Piqûre mortelle sous 15 %. Étourdissez ou achevez vite.",
                "적 체력 15% 미만에 즉사 공격이 옵니다. 기절시키거나 처치하세요.",
                "敌人低于15%会放致命一击，眩晕或速杀。",
                "敵人低於15%會放致命一擊，暈眩或速殺。",
            ]);
        Add([14181],
            [
                "敵HP30%未満で広範囲攻撃。スタンか壁で回避。",
                "Huge hit below 30%. Stun or hide behind a wall.",
                "Großer Angriff unter 30 %. Betäuben oder hinter eine Wand.",
                "Attaque massive sous 30 %. Étourdissez ou abritez-vous.",
                "적 체력 30% 미만에 광역 공격입니다. 기절시키거나 벽 뒤로 가세요.",
                "敌人低于30%放大范围攻击，眩晕或躲墙后。",
                "敵人低於30%放大範圍攻擊，暈眩或躲牆後。",
            ]);
        Add([14192],
            [
                "非戦闘時の全体攻撃は即死級。壁で隠れるか釣って止める。",
                "Lethal blast before combat. Use a wall or pull to stop it.",
                "Tödlicher Angriff vor Kampfbeginn. Hinter eine Wand oder angreifen.",
                "Frappe mortelle hors combat. Abritez-vous ou engagez le combat.",
                "전투 전 즉사급 공격을 합니다. 벽 뒤로 숨거나 선공해 막으세요.",
                "未开战时放致命全屏攻击。躲墙后或开怪打断。",
                "未開戰時放致命全場攻擊。躲牆後或開怪打斷。",
            ]);
        Add([14198],
            [
                "前方半面を4連続。最後まで背後にいる。",
                "Four frontal sweeps. Stay behind for all four.",
                "Vier Fronttreffer. Bis zum Ende dahinter bleiben.",
                "Quatre balayages frontaux. Restez derrière jusqu’au bout.",
                "전방 절반 공격 4회입니다. 끝까지 뒤에 서세요.",
                "正面半场四连，留在背后直到结束。",
                "正面半場四連，留在背後直到結束。",
            ]);
        Add([14210],
            [
                "敵HP30%未満の単体強攻撃を中断。",
                "Interrupt the heavy strike below 30%.",
                "Unter 30 % den schweren Schlag unterbrechen.",
                "Interrompez le coup puissant sous 30 %.",
                "적 체력 30% 미만에 강한 단일 공격을 차단하세요.",
                "敌人低于30%时打断单体重击。",
                "敵人低於30%時打斷單體重擊。",
            ]);

        EnemyText = glyphs.ToString();
    }
}
