using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
string root = Path.GetFullPath(args[0]);
Color blue=Color.FromArgb(30,78,214), orange=Color.FromArgb(244,122,24), edge=Color.FromArgb(110,94,70);
using var img=new Bitmap(256,256,PixelFormat.Format32bppArgb);
using(var g=Graphics.FromImage(img))
{
    g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;
    PointF P(double x,double y,double z)=>new((float)(126+.85*x-.85*y),(float)(154+.43*x+.43*y-z));
    using var steel=new Pen(blue,10){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
    using var brace=new Pen(blue,7){StartCap=LineCap.Round,EndCap=LineCap.Round};
    using var outline=new Pen(edge,5){LineJoin=LineJoin.Round};
    void Face(Color c,params PointF[] p){using var b=new SolidBrush(c);g.FillPolygon(b,p);g.DrawPolygon(outline,p);}
    foreach(var q in new[]{(-55d,-45d),(55d,-45d),(-55d,45d),(55d,45d)})
    {g.DrawLine(steel,P(q.Item1,q.Item2,-45),P(q.Item1,q.Item2,76));g.DrawLine(steel,P(q.Item1-10,q.Item2,-45),P(q.Item1+10,q.Item2,-45));}
    foreach(double y in new[]{-45d,45d})
    {g.DrawLine(steel,P(-55,y,15),P(55,y,15));g.DrawLine(brace,P(-55,y,-40),P(55,y,70));g.DrawLine(brace,P(55,y,-40),P(-55,y,70));}
    g.DrawLine(steel,P(-55,-45,15),P(-55,45,15));
    Face(Color.FromArgb(205,185,148),P(-70,60,75),P(70,60,75),P(70,60,94),P(-70,60,94));
    Face(Color.FromArgb(226,208,174),P(70,-60,75),P(70,60,75),P(70,60,94),P(70,-60,94));
    Face(Color.FromArgb(243,230,205),P(-70,-60,94),P(70,-60,94),P(70,60,94),P(-70,60,94));
    using var measure=new Pen(orange,8){StartCap=LineCap.Round,EndCap=LineCap.Round};
    g.DrawLine(measure,224,81,224,198);g.DrawLine(measure,213,81,235,81);g.DrawLine(measure,213,198,235,198);
    using var paper=new SolidBrush(Color.FromArgb(243,230,205));g.FillRectangle(paper,148,179,56,48);
    using var table=new Pen(orange,6);g.DrawRectangle(table,148,179,56,48);g.DrawLine(table,148,195,204,195);g.DrawLine(table,148,211,204,211);g.DrawLine(table,177,179,177,227);
}
img.Save(Path.Combine(root,"tools/KalipIskele20261206/icon256.png"),ImageFormat.Png);
using var small=new Bitmap(32,32,PixelFormat.Format32bppArgb);
using(var g=Graphics.FromImage(small)){g.Clear(Color.Transparent);g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.DrawImage(img,new Rectangle(0,0,32,32));}
small.Save(Path.Combine(root,"ST4_Yardimci/Icons/ba_kalipiskelemetraj.png"),ImageFormat.Png);
small.Save(Path.Combine(root,"ST4_Plan_ID_Ciz/Icons/kalip_iskele_metraj_monolit.png"),ImageFormat.Png);
