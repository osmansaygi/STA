using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
// GENELMETRAJ Monolit simgesi: kat kat beton plaklar (fildişi), üstlerinde kobalt donatı, önde turuncu özet tablo.
string root = Path.GetFullPath(args[0]);
Color blue=Color.FromArgb(30,78,214), orange=Color.FromArgb(244,122,24), edge=Color.FromArgb(110,94,70);
using var img=new Bitmap(256,256,PixelFormat.Format32bppArgb);
using(var g=Graphics.FromImage(img))
{
    g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;
    PointF P(double x,double y,double z)=>new((float)(112+.85*x-.85*y),(float)(150+.43*x+.43*y-z));
    using var outline=new Pen(edge,5){LineJoin=LineJoin.Round};
    void Face(Color c,params PointF[] p){using var b=new SolidBrush(c);g.FillPolygon(b,p);g.DrawPolygon(outline,p);}
    void Plak(double a,double z,double t)
    {
        Face(Color.FromArgb(205,185,148),P(-a,a,z),P(a,a,z),P(a,a,z+t),P(-a,a,z+t));
        Face(Color.FromArgb(226,208,174),P(a,-a,z),P(a,a,z),P(a,a,z+t),P(a,-a,z+t));
        Face(Color.FromArgb(243,230,205),P(-a,-a,z+t),P(a,-a,z+t),P(a,a,z+t),P(-a,a,z+t));
    }
    using var bar=new Pen(blue,8){StartCap=LineCap.Round,EndCap=LineCap.Round};
    void Donati(double a,double z){foreach(double y in new[]{-a*0.45,0,a*0.45}) g.DrawLine(bar,P(-a*0.8,y,z),P(a*0.8,y,z));}
    // üç kat: alttan üste daralan plaklar (kat kat)
    Plak(70,-30,22); Plak(56,22,22); Plak(42,74,22);
    Donati(42,97);
    // önde turuncu özet tablo (çizelge)
    using var paper=new SolidBrush(Color.FromArgb(250,240,222));
    var r=new Rectangle(150,150,90,84);
    g.FillRectangle(paper,r);
    using var tp=new Pen(orange,7){LineJoin=LineJoin.Miter};
    g.DrawRectangle(tp,r);
    using var tl=new Pen(orange,5);
    g.DrawLine(tl,r.Left,r.Top+28,r.Right,r.Top+28);g.DrawLine(tl,r.Left,r.Top+56,r.Right,r.Top+56);g.DrawLine(tl,r.Left+34,r.Top,r.Left+34,r.Bottom);
    using var fill=new SolidBrush(orange);g.FillRectangle(fill,r.Left,r.Top,r.Width,14);
}
img.Save(Path.Combine(root,"tools/GenelMetraj20261206/icon256.png"),ImageFormat.Png);
using var small=new Bitmap(32,32,PixelFormat.Format32bppArgb);
using(var g=Graphics.FromImage(small)){g.Clear(Color.Transparent);g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.DrawImage(img,new Rectangle(0,0,32,32));}
small.Save(Path.Combine(root,"ST4_Yardimci/Icons/ba_genelmetraj.png"),ImageFormat.Png);
small.Save(Path.Combine(root,"ST4_Plan_ID_Ciz/Icons/genel_metraj_monolit.png"),ImageFormat.Png);
using var big=new Bitmap(128,128,PixelFormat.Format32bppArgb);
using(var g=Graphics.FromImage(big)){g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;g.DrawImage(small,new Rectangle(0,0,128,128));}
big.Save(Path.Combine(root,"tools/GenelMetraj20261206/icon32_x4.png"),ImageFormat.Png);
