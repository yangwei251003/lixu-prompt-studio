using System;
using System.IO;
using System.Xml.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
class IconMaker {
    static Brush Fill(XElement shape){return (Brush)new BrushConverter().ConvertFromString(shape.Attribute("fill").Value);}
    static double N(XElement shape,string key){return (double)shape.Attribute(key);}
    static byte[] Sample(XElement svg,int n){
        var v=new DrawingVisual();
        using(var g=v.RenderOpen()){
            g.PushTransform(new ScaleTransform(n/48.0,n/48.0));
            foreach(var s in svg.Elements()){
                if(s.Name.LocalName=="rect")g.DrawRoundedRectangle(Fill(s),null,new Rect(N(s,"x"),N(s,"y"),N(s,"width"),N(s,"height")),N(s,"rx"),N(s,"rx"));
                if(s.Name.LocalName=="circle")g.DrawEllipse(Fill(s),null,new Point(N(s,"cx"),N(s,"cy")),N(s,"r"),N(s,"r"));
                if(s.Name.LocalName=="path")g.DrawGeometry(Fill(s),null,Geometry.Parse(s.Attribute("d").Value));
            }
            g.Pop();
        }
        var pixels=new RenderTargetBitmap(n,n,96,96,PixelFormats.Pbgra32);pixels.Render(v);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(pixels));
        using(var stream=new MemoryStream()){encoder.Save(stream);return stream.ToArray();}
    }
    [STAThread]static void Main(){
        var svg=XElement.Load("web/mark.svg");
        int[] sizes={16,20,24,32,40,48,64,128,256};
        var data=Array.ConvertAll(sizes,n=>Sample(svg,n));
        using(var f=new BinaryWriter(File.Create("Lixu.ico"))){
            f.Write((short)0);f.Write((short)1);f.Write((short)sizes.Length);
            int at=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++){
                f.Write((byte)sizes[i]);f.Write((byte)sizes[i]);f.Write((short)0);f.Write((short)1);f.Write((short)32);
                f.Write(data[i].Length);f.Write(at);at+=data[i].Length;
            }
            foreach(var bytes in data)f.Write(bytes);
        }
    }
}
