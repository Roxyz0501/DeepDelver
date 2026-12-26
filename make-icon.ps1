# Original Deep Delver icon. Run on Windows with pwsh -File make-icon.ps1.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName PresentationCore
$refs = @([System.Drawing.Bitmap].Assembly.Location, [System.Drawing.PointF].Assembly.Location) +
    @(Get-ChildItem $PSHOME -Filter 'System.Private.Windows.*.dll' | ForEach-Object FullName)
Add-Type -ReferencedAssemblies ($refs | Select-Object -Unique) -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

public sealed class DeepDelverIcon
{
    readonly Graphics g;
    DeepDelverIcon(Graphics target) { g = target; }
    static Color C(int rgb, int a = 255) => Color.FromArgb(a, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
    static PointF[] Points(float[] xy)
    {
        var p = new PointF[xy.Length/2];
        for (int i=0; i<p.Length; i++) p[i] = new PointF(xy[i*2],xy[i*2+1]);
        return p;
    }
    static LinearGradientBrush Ramp(float x, float y, float x2, float y2, params int[] palette)
    {
        var colors = new Color[palette.Length];
        var stops = new float[palette.Length];
        for (int i=0;i<palette.Length;i++) { colors[i]=C(palette[i]); stops[i]=(float)i/(palette.Length-1); }
        var b = new LinearGradientBrush(new PointF(x,y),new PointF(x2,y2),colors[0],colors[colors.Length-1]);
        b.InterpolationColors = new ColorBlend { Colors=colors,Positions=stops };
        return b;
    }
    void Poly(int color, params float[] points)
    {
        using (var b = new SolidBrush(C(color))) g.FillPolygon(b,Points(points));
    }
    void Facet(int top,int bottom, params float[] xy)
    {
        float y=1000, end=-1000;
        for (int i=1;i<xy.Length;i+=2) { y=Math.Min(y,xy[i]); end=Math.Max(end,xy[i]); }
        using (var b = Ramp(0,y-1,0,end+1,top,bottom)) g.FillPolygon(b,Points(xy));
    }
    void Line(int color,float width,params float[] xy)
    {
        using (var p = new Pen(C(color),width) { LineJoin=LineJoin.Bevel }) g.DrawLines(p,Points(xy));
    }
    void Glow(float cx,float cy,float rx,float ry,int color,int alpha)
    {
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(cx-rx,cy-ry,2*rx,2*ry);
            using (var b = new PathGradientBrush(path))
            {
                b.CenterColor=C(color,alpha);
                b.SurroundColors=new [] { C(color,0) };
                g.FillPath(b,path);
            }
        }
    }
    void Star(float x,float y,float r, int c)
    {
        Glow(x,y,r*1.8f,r*1.8f,c,68);
        float a=r*0.17f, h=r*0.76f;
        Poly(c,x,y-r,x+a,y-a,x+h,y,x+a,y+a,x,y+r,x-a,y+a,x-h,y,x-a,y-a);
    }
    static GraphicsPath Arch(int x,int peak)
    {
        var p = new GraphicsPath();
        int shoulder = 123 + peak/2, top = 104 + x/2;
        p.AddLine(x,403,x,230);
        p.AddBezier(x,230,x,shoulder,top,peak+53,256,peak);
        p.AddBezier(256,peak,512-top,peak+53,512-x,shoulder,512-x,230);
        p.AddLine(512-x,230,512-x,403);
        p.CloseFigure();
        return p;
    }
    void Door(int x,int peak, params int[] colors)
    {
        using (var path = Arch(x,peak))
        using (var b = Ramp(0,peak-2,0,405,colors)) g.FillPath(b,path);
    }
    void Pair(Action side)
    {
        side();
        var saved=g.Save();
        g.TranslateTransform(512,0); g.ScaleTransform(-1,1);
        side(); g.Restore(saved);
    }
    void Gate()
    {
        g.Clear(C(0x070e21));
        Pair(() => {
            Facet(0x23385d,0x121d3b,0,0,188,0,96,48,0,140);
            Facet(0x142342,0x080e24,0,0,144,0,61,47,0,102);
            Line(0x3b5172,3,0,109,68,47,163,0);
            Poly(0x34415a,0,0,79,0,52,12,14,45,0,71);
            Poly(0x101c37,0,0,64,0,20,19,0,52);
        });
        Door(11,4,0x805e40,0x403e56,0x03091a);
        Door(16,9,0x10162b,0x081226);
        Door(22,17,0x536586,0x253657,0x111c39,0x203956);
        Pair(() => {
            Line(0x78859d,2,138,60,171,109);
            Line(0x101b36,7,136,60,166,109);
            Line(0x667799,2,56,124,128,163);
            Line(0x0d1a33,7,52,124,125,165);
            Line(0x0e1630,7,16,203,96,208);
        });
        Door(40,32,0x0b142d,0x051025);
        Door(44,36,0xbc8654,0x76502d,0x9a7137,0x3e3041);
        Door(49,41,0xffedaa,0xe5aa51,0xffe8a2,0xaf703c,0xffdf93);
        Door(59,50,0x754629,0x472635,0x8d542b,0x140f20);
        Door(65,56,0x192340,0x243459,0x10243d);
        Door(77,65,0x796044,0xffdc98,0x997a49,0x513e3e);
        Door(81,69,0x080f25,0x0a1b38,0x10496b,0x070d25);
        Pair(() => {
            // Capitals and fluted pillars.
            Facet(0x1d3051,0x0b142e,14,224,94,224,94,379,14,396);
            Poly(0x0b1731,32,229,53,229,53,373,32,385);
            Poly(0x495779,19,229,27,229,27,391,19,394);
            Facet(0xe7aa51,0x654438,54,230,63,230,63,384,54,390);
            Facet(0x516684,0x184267,67,229,82,229,82,375,67,380);
            Facet(0xd29544,0xffdfa0,81,229,87,229,87,370,81,375);
            Facet(0x316489,0x0d3e5c,87,229,94,229,94,373,87,374);
            Poly(0x080f25,9,216,98,216,98,235,86,250,23,250,9,236);
            Facet(0x627491,0x223351,15,220,93,220,93,233,81,241,26,241,15,233);
            Facet(0xffe3a1,0xb67a41,12,216,98,216,94,225,16,225);
            Poly(0x293759,4,371,18,351,90,351,107,375,108,408,4,422);
            Facet(0xd4954b,0x68422e,18,348,92,348,98,357,12,357);
            Line(0x657496,3,9,367,103,367);
            Poly(0x0a1630,0,391,108,380,117,452,0,482);
        });
        // The keystone repeats the silhouette of the main gem.
        Poly(0x11182c,200,30,256,4,312,30,298,71,256,87,214,71);
        Facet(0xfff3b2,0xab6734,208,33,256,10,304,33,292,65,256,80,220,65);
        Facet(0x435677,0x0c162c,216,36,256,17,296,36,286,60,256,73,226,60);
        Poly(0xefd28a,256,21,273,43,256,67,239,43);
        Poly(0x61fff1,256,28,267,43,256,59,245,43);
        Poly(0x0a918e,267,43,256,59,256,39);
        Poly(0xe2ffff,256,28,256,39,245,43);
    }
    void Sky()
    {
        Glow(256,254,185,203,0x138c94,132);
        var random=new Random(817);
        for (int i=0;i<42;i++)
        {
            int x=random.Next(100,412),y=random.Next(102,344);
            if (y<95+Math.Abs(x-256)*0.7) continue;
            float r=0.7f+(float)random.NextDouble()*1.7f;
            using (var b=new SolidBrush(C(0xafffff,random.Next(65,180)))) g.FillEllipse(b,x-r,y-r,r*2,r*2);
        }
        Pair(() => {
            Facet(0x10365b,0x07162c,94,280,113,307,124,283,136,321,167,295,221,376,94,400);
            Poly(0x0a1731,94,278,107,318,122,324,133,349,145,339,176,374,94,410);
            Line(0x275b74,3,94,278,107,318,122,324,133,349);
        });
    }
    void Steps()
    {
        Facet(0x10203c,0x03071a,0,399,150,362,362,362,512,399,512,512,0,512);
        int[] y={362,376,396,423,459,507,565};
        int[] w={65,78,99,126,161,208,270};
        for (int i=0;i<6;i++)
        {
            int a=y[i], b=y[i+1], e=a+(b-a)*2/5;
            int left=256-w[i], outer=256-w[i+1];
            Facet(0x102341,0x060e23,outer,e,512-outer,e,512-outer,b,outer,b);
            using (var brush=Ramp(outer-2,0,514-outer,0,0x1e385f,0x417598,0x80d1d0,0x417598,0x1e385f))
                g.FillPolygon(brush,Points(new float[] {left,a,512-left,a,512-outer,e,outer,e}));
            Line(0x71b1be,2,outer,e,512-outer,e);
            if (i>1) {
                int seam=256+w[i]*(i%2==0?1:-1)/2;
                Line(0x0f223b,2,seam,a,seam+(seam<256?-7:7),e);
            }
        }
        Pair(() => {
            Facet(0x51638a,0x101932,99,360,188,360,32,512,0,512,0,421);
            Poly(0x112245,0,423,114,360,169,360,0,498);
            Line(0x070f24,7,41,397,115,411);
            Line(0x0b152a,8,0,443,59,462);
            Poly(0x54432e,0,493,170,360,189,360,34,512,0,512);
            Facet(0xf5cb7e,0x985532,166,360,185,360,17,512,0,512,0,496);
            Line(0xfbd385,3,185,360,17,512);
        });
        Glow(256,364,126,37,0x36ffeb,205);
        Glow(256,365,65,5,0xf0ffff,245);
    }
    void Gem()
    {
        Glow(256,229,184,179,0x10e7ca,202);
        Glow(255,227,145,163,0x33ffff,182);
        Glow(256,110,54,56,0x8bfff2,111);
        Star(148,163,9,0xffe6a0);
        Star(120,254,21,0xffe8b3);
        Star(163,309,10,0xc3fff5);
        Star(377,205,13,0xbaffef);
        Star(367,288,23,0xffe8a3);
        Star(319,125,8,0xffecc2);
        // Crown, table and pavilion facets each catch different parts of the light.
        Poly(0x99fff1,256,96,359,195,333,273,256,346,176,267,153,195);
        Facet(0xc9ffff,0x23e3d4,256,96,153,195,211,208);
        Facet(0xefffff,0x83ffe1,256,96,211,208,294,173);
        Facet(0x44efdc,0x0ba6bd,256,96,294,173,359,195);
        Facet(0x0076a1,0x05d7b9,153,195,211,208,176,267);
        Facet(0xeaffff,0x1ae5c3,211,208,294,173,303,256,226,289);
        Facet(0x11c7be,0x007491,294,173,359,195,303,256);
        Facet(0x0b5184,0x13c6b5,359,195,333,273,303,256);
        Facet(0x44f9e0,0x00889c,211,208,176,267,226,289);
        Facet(0x0899a8,0x2ef5ca,176,267,226,289,256,346);
        Facet(0x08748d,0x4dffd4,226,289,303,256,256,346);
        Facet(0x135883,0x12d1b5,303,256,333,273,256,346);
        Poly(0xffffff,256,96,211,208,223,187);
        Poly(0xbaffee,226,289,303,256,233,292);
        Poly(0x8dffed,294,173,359,195,299,182);
        Line(0xddfffa,4,256,96,153,195,176,267,256,346);
        Line(0x65ffe1,4,256,96,359,195,333,273,256,346);
        Line(0xedffff,3,153,195,211,208,294,173);
        Line(0xa0fff5,2,176,267,211,208,226,289,256,346);
        Line(0x7efbe3,2,294,173,303,256,256,346);
        Star(183,166,31,0xfaffff);
        Star(331,275,12,0xdffff5);
        Glow(256,343,35,35,0x78fff3,171);
    }
    public static void Render(System.IO.Stream dest)
    {
        const int scale=3;
        using (var source=new Bitmap(512*scale,512*scale,PixelFormat.Format32bppPArgb))
        using (var output=new Bitmap(512,512,PixelFormat.Format24bppRgb))
        {
            using (var graphics=Graphics.FromImage(source))
            {
                graphics.SmoothingMode=SmoothingMode.AntiAlias;
                graphics.ScaleTransform(scale,scale);
                var icon=new DeepDelverIcon(graphics);
                icon.Gate(); icon.Sky(); icon.Steps(); icon.Gem();
            }
            using (var graphics=Graphics.FromImage(output))
            {
                graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode=PixelOffsetMode.HighQuality;
                graphics.DrawImage(source,0,0,512,512);
            }
            output.Save(dest,ImageFormat.Png);
        }
    }
}
"@
$folder = Join-Path $PSScriptRoot 'DeepDelver/images'
[void][IO.Directory]::CreateDirectory($folder)
# Windows Imaging Component applies lossless row filtering to the RGB artwork.
$pixels = [IO.MemoryStream]::new()
try {
    [DeepDelverIcon]::Render($pixels)
    $pixels.Position = 0
    $encoder = [System.Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($pixels))
    $file = [IO.File]::Create((Join-Path $folder 'icon.png'))
    try { $encoder.Save($file) } finally { $file.Dispose() }
} finally { $pixels.Dispose() }
