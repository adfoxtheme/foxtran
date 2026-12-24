using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Globalization;
using System.Linq;

sealed class LanguageChoice {
 public readonly string Code,Name,Target,Pattern;
 LanguageChoice(string row){
  var parts=row.Split('|');
  Code=parts[0]; Name="Tiếng "+parts[1]; Target=parts[2]; Pattern=parts[3];
 }
 public override string ToString(){return Name;}
 // Target retains the original API and settings values, independently of the UI.
 const string Rows=@"vn|Việt|Tiếng Việt|r
gb|Anh|English|n
th|Thái|ไทย|rwnnwr
cn|Trung (giản thể)|简体中文|r
tw|Trung (phồn thể)|繁體中文|r
jp|Nhật|日本語|w
kr|Hàn|한국어|w
fr|Pháp|Français|:bwr
de|Đức|Deutsch|kry
es|Tây Ban Nha|Español|ryyr
ru|Nga|Русский|wbr
pt|Bồ Đào Nha|Português|:ggrrr
it|Ý|Italiano|:gwr
id|Indonesia|Bahasa Indonesia|rw
ae|Ả Rập|Arabic|gwk
in|Hindi|Hindi|owg
bd|Bengal|Bengali|g
la|Lào|Lao|rnnr
kh|Khmer|Khmer|brrb
mm|Myanmar|Burmese|ygr
my|Mã Lai|Malay|rwrwrwrwrwrwrw
ph|Filipino|Filipino|br
tr|Thổ Nhĩ Kỳ|Turkish|r
nl|Hà Lan|Dutch|rwb
pl|Ba Lan|Polish|wr
ua|Ukraina|Ukrainian|by
se|Thụy Điển|Swedish|b
no|Na Uy|Norwegian|r
dk|Đan Mạch|Danish|r
fi|Phần Lan|Finnish|w
is|Iceland|Icelandic|b
cz|Séc|Czech|wr
sk|Slovak|Slovak|wbr
hu|Hungary|Hungarian|rwg
ro|Rumani|Romanian|:byr
bg|Bulgaria|Bulgarian|wgr
gr|Hy Lạp|Greek|bwbwbwbwb
ie|Ireland|Irish|:gwo
ee|Estonia|Estonian|bkw
lv|Latvia|Latvian|mmwmm
lt|Litva|Lithuanian|ygr
ge|Gruzia|Georgian|w
am|Armenia|Armenian|rbo
az|Azerbaijan|Azerbaijani|crg
il|Do Thái|Hebrew|wwbwwwwwwbww
pk|Urdu|Urdu|g
ir|Ba Tư|Persian|gwr
uz|Uzbek|Uzbek|cccrwwwrggg
mn|Mông Cổ|Mongolian|:rbr
ke|Swahili|Swahili|kkkwrrrwggg
ng|Hausa|Hausa|:gwg
ng|Yoruba|Yoruba|:gwg
ng|Igbo|Igbo|:gwg
in|Tamil|Tamil|owg
in|Telugu|Telugu|owg
in|Marathi|Marathi|owg
in|Gujarati|Gujarati|owg
in|Kannada|Kannada|owg
in|Malayalam|Malayalam|owg
in|Punjab|Punjabi|owg
in|Odia|Odia|owg";
 public static readonly LanguageChoice[] All=Rows.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)
  .Select(x=>new LanguageChoice(x)).OrderBy(x=>x.Name,StringComparer.Create(new CultureInfo("vi-VN"),true)).ToArray();
 public static void Setup(ComboBox box){
  box.DrawMode=DrawMode.OwnerDrawFixed;
  box.ItemHeight=Math.Max(24,box.Font.Height+6);
  box.IntegralHeight=false;box.DropDownHeight=box.ItemHeight*10+2;
  box.DrawItem+=delegate(object sender,DrawItemEventArgs e){
   e.DrawBackground();
   if(e.Index<0)return;
   var entry=(LanguageChoice)box.Items[e.Index];
   var b=e.Bounds;
   entry.Draw(e.Graphics,b.Left+6,b.Top+(b.Height-16)/2);
   TextRenderer.DrawText(e.Graphics,entry.Name,e.Font,new Rectangle(b.Left+38,b.Top,b.Width-40,b.Height),
    e.ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
   e.DrawFocusRectangle();
  };
  box.Items.AddRange(All);
 }
 static Brush Paint(char c){
  switch(c){
   case 'r':return Brushes.Crimson;case 'b':return Brushes.RoyalBlue;case 'n':return Brushes.MidnightBlue;
   case 'g':return Brushes.SeaGreen;case 'o':return Brushes.DarkOrange;case 'k':return Brushes.Black;
   case 'y':return Brushes.Gold;case 'm':return Brushes.Maroon;case 'c':return Brushes.DeepSkyBlue;
   default:return Brushes.White;
  }
 }
 static void Star(Graphics g,Brush color,float x,float y,float r,int points=5){
  var pts=new PointF[2*points];
  for(int i=0;i<pts.Length;i++){
   double a=i*Math.PI/points, d=i%2==0?r:r*0.42;
   pts[i]=new PointF(x+(float)(d*Math.Sin(a)),y-(float)(d*Math.Cos(a)));
  }
  g.FillPolygon(color,pts);
 }
 static void Cross(Graphics g,Brush color,float x,float width){
  g.FillRectangle(color,x-width/2,0,width,20);g.FillRectangle(color,0,10-width/2,30,width);
 }
 public void Draw(Graphics g,int x,int y){
  var state=g.Save();
  try{
   g.TranslateTransform(x,y);g.ScaleTransform(.8f,.8f);g.SetClip(new Rectangle(0,0,30,20),CombineMode.Intersect);
   g.SmoothingMode=SmoothingMode.None;
   bool vertical=Pattern.StartsWith(":");string bars=Pattern.TrimStart(':');
   float step=(vertical?30f:20f)/bars.Length;
   for(int i=0;i<bars.Length;i++)
    if(vertical)g.FillRectangle(Paint(bars[i]),i*step,0,step+1,20);
    else g.FillRectangle(Paint(bars[i]),0,i*step,30,step+1);
   g.SmoothingMode=SmoothingMode.AntiAlias;
   Brush w=Brushes.White,r=Paint('r'),b=Paint('b'),n=Paint('n'),gold=Brushes.Gold;
   switch(Code){
    case "vn":Star(g,gold,15,10,7);break;
    case "gb":
     foreach(int width in new[]{4,2})using(var pen=new Pen(width==4?w:r,width)){
      g.DrawLine(pen,0,0,30,20);g.DrawLine(pen,0,20,30,0);
     }
     Cross(g,w,15,7);Cross(g,r,15,4);break;
    case "cn":Star(g,gold,5,5,4);foreach(var p in new[]{new Point(10,2),new Point(12,5),new Point(12,8),new Point(10,11)})Star(g,gold,p.X,p.Y,1.3f);break;
    case "tw":g.FillRectangle(n,0,0,15,10);Star(g,w,7.5f,5,4,12);g.FillEllipse(w,5,2.5f,5,5);break;
    case "jp":g.FillEllipse(r,9,4,12,12);break;
    case "kr":
     g.FillEllipse(b,9,4,12,12);g.FillPie(r,9,4,12,12,210,180);
     g.FillEllipse(r,9.5f,5.5f,6,6);g.FillEllipse(b,14.5f,8.5f,6,6);
     foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1})
     for(int k=-1;k<=1;k++)g.DrawLine(Pens.Black,15+i*(7+k),10+j*(7+k),15+i*(10+k),10+j*(3+k));break;
    case "pt":g.FillEllipse(gold,8,6,8,8);g.FillRectangle(w,10,7,4,5);g.FillRectangle(r,11,8,2,3);break;
    case "es":g.FillRectangle(r,7,8,4,5);g.FillRectangle(gold,8,9,2,2);break;
    case "ae":g.FillRectangle(r,0,0,8,20);break;
    case "in":g.DrawEllipse(Pens.Navy,12,7,6,6);Star(g,n,15,10,3,12);break;
    case "bd":g.FillEllipse(r,7,4,12,12);break;
    case "la":g.FillEllipse(w,11,6,8,8);break;
    case "kh":g.FillRectangle(w,8,12,14,2);for(int i=0;i<3;i++)g.FillRectangle(w,10+i*4,i==1?6:8,3,6);break;
    case "mm":Star(g,w,15,10,9);break;
    case "my":g.FillRectangle(n,0,0,16,11);g.FillEllipse(gold,2,1,9,9);g.FillEllipse(n,4,1,8,8);Star(g,gold,11,5,4,14);break;
    case "ph":g.FillPolygon(w,new[]{new Point(0,0),new Point(16,10),new Point(0,20)});Star(g,gold,6,10,4,8);break;
    case "pk":case "az":case "tr":
     if(Code=="pk")g.FillRectangle(w,0,0,7,20);
     float size=Code=="az"?6:11, cx=Code=="pk"?17:13;
     g.FillEllipse(w,cx-size/2,10-size/2,size,size);g.FillEllipse(Code=="pk"?Paint('g'):r,cx-size*.28f,10-size*.43f,size*.86f,size*.86f);
     Star(g,w,cx+size*.69f,10,size*.28f);break;
    case "se":Cross(g,gold,11,4);break;
    case "dk":Cross(g,w,10,3);break;
    case "fi":Cross(g,n,11,5);break;
    case "no":case "is":Cross(g,w,11,6);Cross(g,Code=="no"?n:r,11,3);break;
    case "cz":g.FillPolygon(n,new[]{new Point(0,0),new Point(15,10),new Point(0,20)});break;
    case "sk":g.FillEllipse(r,5,5,9,10);g.FillRectangle(w,9,6,1,7);g.FillRectangle(w,6,10,7,1);g.FillRectangle(w,7,8,5,1);break;
    case "gr":g.FillRectangle(b,0,0,11,11);g.FillRectangle(w,4,0,3,11);g.FillRectangle(w,0,4,11,3);break;
    case "ge":Cross(g,r,15,4);foreach(int a in new[]{6,23})foreach(int d in new[]{4,16}){g.FillRectangle(r,a-2,d-1,5,2);g.FillRectangle(r,a,d-3,1,6);}break;
    case "il":foreach(int sign in new[]{1,-1})g.DrawPolygon(Pens.Blue,new[]{new Point(15,10-sign*5),new Point(10,10+sign*3),new Point(20,10+sign*3)});break;
    case "ir":g.DrawEllipse(Pens.Red,13,8,4,4);g.FillRectangle(r,14,7,2,6);break;
    case "uz":g.FillEllipse(w,2,1,5,5);g.FillEllipse(Paint('c'),3,1,5,5);for(int i=0;i<12;i++)g.FillRectangle(w,8+i%4*2,1+i/4*2,1,1);break;
    case "mn":g.FillRectangle(gold,2,7,6,8);g.FillEllipse(gold,3,3,4,4);break;
    case "ke":g.FillEllipse(Brushes.Black,11,3,8,14);g.FillEllipse(r,13,4,4,12);g.FillEllipse(w,14,8,2,4);break;
   }
  }finally{g.Restore(state);}
  using(var border=new Pen(Color.FromArgb(48,0,0,0)))g.DrawRectangle(border,x,y,24,16);
 }
}
