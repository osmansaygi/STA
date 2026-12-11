using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
// KALIPISKELESI simgesi (Monolit): fildişi döşeme, turuncu taşıyıcı kirişler, kobalt dikmeler.
string root = Path.GetFullPath(args[0]);
Color blue=Color.FromArgb(30,78,214), orange=Color.FromArgb(244,122,24), edge=Color.FromArgb(110,94,70);
using var img=new Bitmap(256,256,PixelFormat.Format32bppArgb);
using(var g=Graphics.FromImage(img))
{
    g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;
    PointF P(double x,double y,double z)=>new((float)(128+.66*x-.66*y),(float)(128+.33*x+.33*y-.8*z));
    using var steel=new Pen(blue,13){StartCap=LineCap.Round,EndCap=LineCap.Round};
    using var foot=new Pen(blue,9){StartCap=LineCap.Round,EndCap=LineCap.Round};
    using var beam=new Pen(orange,13){StartCap=LineCap.Round,EndCap=LineCap.Round};
    using var outline=new Pen(edge,5){LineJoin=LineJoin.Round};
    void Face(Color c,params PointF[] p){using var b=new SolidBrush(c);g.FillPolygon(b,p);g.DrawPolygon(outline,p);}
    // arka sıra dikmeler
    foreach(double x in new[]{-60d,60d}){g.DrawLine(steel,P(x,-50,-70),P(x,-50,58));g.DrawLine(foot,P(x-16,-50,-70),P(x+16,-50,-70));}
    // taşıyıcı kirişler (turuncu)
    g.DrawLine(beam,P(-78,-50,62),P(78,-50,62));
    // ön sıra dikmeler
    foreach(double x in new[]{-60d,0d,60d}){g.DrawLine(steel,P(x,50,-70),P(x,50,58));g.DrawLine(foot,P(x-16,50,-70),P(x+16,50,-70));}
    g.DrawLine(beam,P(-78,50,62),P(78,50,62));
    // döşeme (fildişi beton)
    Face(Color.FromArgb(205,185,148),P(-84,66,72),P(84,66,72),P(84,66,98),P(-84,66,98));
    Face(Color.FromArgb(226,208,174),P(84,-66,72),P(84,66,72),P(84,66,98),P(84,-66,98));
    Face(Color.FromArgb(243,230,205),P(-84,-66,98),P(84,-66,98),P(84,66,98),P(-84,66,98));
}
img.Save(Path.Combine(root,"tools/KalipIskelesi20261210/icon256.png"),ImageFormat.Png);
using var small=new Bitmap(32,32,PixelFormat.Format32bppArgb);
using(var g=Graphics.FromImage(small)){g.Clear(Color.Transparent);g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.DrawImage(img,new Rectangle(0,0,32,32));}
small.Save(Path.Combine(root,"ST4_Plan_ID_Ciz/Icons/kalip_iskelesi_monolit.png"),ImageFormat.Png);
