using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
// CEPHEISKELESI simgesi (Monolit): fildişi bina cephesi, önünde kobalt iskele dikmeleri, turuncu platform ve çapraz.
string root = Path.GetFullPath(args[0]);
Color blue=Color.FromArgb(30,78,214), orange=Color.FromArgb(244,122,24), edge=Color.FromArgb(110,94,70);
using var img=new Bitmap(256,256,PixelFormat.Format32bppArgb);
using(var g=Graphics.FromImage(img))
{
    g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;
    PointF P(double x,double y,double z)=>new((float)(128+.66*x-.66*y),(float)(140+.33*x+.33*y-.8*z));
    using var steel=new Pen(blue,13){StartCap=LineCap.Round,EndCap=LineCap.Round};
    using var thin=new Pen(blue,8){StartCap=LineCap.Round,EndCap=LineCap.Round};
    using var plat=new Pen(orange,14){StartCap=LineCap.Round,EndCap=LineCap.Round};
    using var diag=new Pen(orange,8){StartCap=LineCap.Round,EndCap=LineCap.Round};
    using var outline=new Pen(edge,5){LineJoin=LineJoin.Round};
    void Face(Color c,params PointF[] p){using var b=new SolidBrush(c);g.FillPolygon(b,p);g.DrawPolygon(outline,p);}
    // bina (fildişi beton blok): arkada
    double y0=-95,y1=-25,x0=-70,x1=80,zt=120,zb=-80;
    Face(Color.FromArgb(243,230,205),P(x0,y0,zt),P(x1,y0,zt),P(x1,y1,zt),P(x0,y1,zt));
    Face(Color.FromArgb(226,208,174),P(x1,y0,zb),P(x1,y1,zb),P(x1,y1,zt),P(x1,y0,zt));
    Face(Color.FromArgb(205,185,148),P(x0,y1,zb),P(x1,y1,zb),P(x1,y1,zt),P(x0,y1,zt));
    // iskele: cephe önünde iki sıra dikme
    foreach(double x in new[]{-60d,70d}) g.DrawLine(thin,P(x,5,zb),P(x,5,100));
    foreach(double z in new[]{-10d,60d}){ g.DrawLine(plat,P(-62,30,z),P(72,30,z)); }
    g.DrawLine(diag,P(-60,58,-10),P(70,58,60));
    foreach(double x in new[]{-60d,70d}){ g.DrawLine(steel,P(x,58,zb),P(x,58,100)); g.DrawLine(thin,P(x-14,58,zb),P(x+14,58,zb)); }
    g.DrawLine(thin,P(-60,58,100),P(70,58,100));
}
img.Save(Path.Combine(root,"tools/CepheIskelesi20261210/icon256.png"),ImageFormat.Png);
using var small=new Bitmap(32,32,PixelFormat.Format32bppArgb);
using(var g=Graphics.FromImage(small)){g.Clear(Color.Transparent);g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.DrawImage(img,new Rectangle(0,0,32,32));}
small.Save(Path.Combine(root,"ST4_Plan_ID_Ciz/Icons/cephe_iskelesi_monolit.png"),ImageFormat.Png);
