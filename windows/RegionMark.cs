using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;

partial class Mieru {
    // Use only explicit names and labels. Never send node addresses to a lookup service.
    static readonly Regex regionTag=new Regex(
        @"(?<JP>日本|东京|東京|大阪|🇯🇵|\b(?:JP|Japan|Tokyo)\b)|"+
        @"(?<HK>香港|🇭🇰|\b(?:HK|Hong Kong)\b)|"+
        @"(?<SG>新加坡|狮城|🇸🇬|\b(?:SG|Singapore)\b)|"+
        @"(?<US>美国|美國|洛杉矶|西雅图|🇺🇸|\b(?:US|USA|United States)\b)|"+
        @"(?<DE>德国|德國|🇩🇪|\b(?:DE|Germany)\b)|"+
        @"(?<FR>法国|法國|🇫🇷|\b(?:FR|France)\b)|"+
        @"(?<IT>意大利|🇮🇹|\b(?:IT|Italy)\b)|"+
        @"(?<NL>荷兰|荷蘭|🇳🇱|\b(?:NL|Netherlands)\b)",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static void RegionMark(Graphics g,string name,int x,int y) {
        var match=regionTag.Match(name);
        if(!match.Success){Txt(g,"\uE774",glyph,Accent,x,y-13,33,46,true);return;}
        var id=match.Groups;
        var state=g.Save();
        g.TranslateTransform(x,y);
        using(var clip=Shape(0,0,31,20,3))
        using(var red=new SolidBrush(Hex(0xe62339)))
        using(var blue=new SolidBrush(Hex(0x204585))) {
            g.SetClip(clip,CombineMode.Intersect);
            g.FillRectangle(Brushes.White,0,0,31,20);
            if(id["JP"].Success)g.FillEllipse(red,9.5f,4,12,12);
            else if(id["HK"].Success) {
                g.FillRectangle(red,0,0,31,20);
                g.TranslateTransform(15.5f,10);
                for(int i=0;i<5;i++){
                    g.FillEllipse(Brushes.White,-1,-7,3.3f,6.8f);
                    g.FillEllipse(red,0,-4,1,1);
                    g.RotateTransform(72);
                }
            } else if(id["SG"].Success) {
                g.FillRectangle(red,0,0,31,10);
                g.FillEllipse(Brushes.White,2,1,8,8);g.FillEllipse(red,4,1,8,8);
                for(int i=0;i<5;i++)g.FillEllipse(Brushes.White,9+(float)Math.Sin(i*1.257)*2,4.5f-(float)Math.Cos(i*1.257)*2,1.3f,1.3f);
            } else if(id["US"].Success) {
                for(int i=0;i<13;i+=2)g.FillRectangle(red,0,i*20f/13,31,20f/13);
                g.FillRectangle(blue,0,0,13,11);
                for(int i=1;i<12;i+=2)for(int j=1;j<11;j+=2)g.FillRectangle(Brushes.White,i,j,1,1);
            } else if(id["DE"].Success) {
                g.FillRectangle(Brushes.Black,0,0,31,7);g.FillRectangle(red,0,7,31,6);g.FillRectangle(Brushes.Gold,0,13,31,7);
            } else if(id["NL"].Success) {
                g.FillRectangle(red,0,0,31,7);g.FillRectangle(blue,0,13,31,7);
            } else {
                g.FillRectangle(id["FR"].Success?(Brush)blue:Brushes.SeaGreen,0,0,10,20);g.FillRectangle(red,21,0,10,20);
            }
        }
        g.Restore(state);
        Box(g,x,y,31,20,3,Color.Transparent,Line);
    }
}
