using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

class MakeIcon {
 static void Main(){
  int[] sizes={16,20,24,32,40,48,64,128,256};
  using(var writer=new BinaryWriter(File.Create("Shiji.ico"))){
   writer.Write((short)0);writer.Write((short)1);writer.Write((short)sizes.Length);
   int offset=6+16*sizes.Length;
   foreach(int size in sizes){
    using(var b=new Bitmap(size,size))
    using(var g=Graphics.FromImage(b))
    using(var path=new GraphicsPath())
    using(var fill=new LinearGradientBrush(new Rectangle(0,0,64,64),Color.FromArgb(114,95,255),Color.FromArgb(55,42,188),65f))
    using(var ms=new MemoryStream()){
     g.SmoothingMode=SmoothingMode.AntiAlias;
     g.ScaleTransform(size/64f,size/64f);
     path.AddArc(0,0,32,32,180,90);path.AddArc(32,0,32,32,270,90);
     path.AddArc(32,32,32,32,0,90);path.AddArc(0,32,32,32,90,90);path.CloseFigure();
     g.FillPath(fill,path);
     using(var p=new Pen(Color.White,8){StartCap=LineCap.Round,EndCap=LineCap.Round}){
      g.DrawLine(p,14,16,33,16);g.DrawLine(p,22,32,42,32);g.DrawLine(p,31,48,50,48);
     }
     using(var brush=new SolidBrush(Color.FromArgb(105,255,213)))g.FillEllipse(brush,44,11,10,10);
     if(size==256)b.Save(ms,ImageFormat.Png);
     else{
      var dib=new BinaryWriter(ms);
      int stride=((size+31)/32)*4;
      dib.Write(40);dib.Write(size);dib.Write(size*2);dib.Write((short)1);dib.Write((short)32);
      dib.Write(0);dib.Write(size*size*4);dib.Write(new byte[16]);
      for(int y=size-1;y>=0;y--)for(int x=0;x<size;x++)dib.Write(b.GetPixel(x,y).ToArgb());
      for(int y=size-1;y>=0;y--){
       var mask=new byte[stride];
       for(int x=0;x<size;x++)if(b.GetPixel(x,y).A==0)mask[x/8]|=(byte)(128>>(x%8));
       dib.Write(mask);
      }
     }
     writer.Write((byte)size);writer.Write((byte)size);writer.Write((short)0);writer.Write((short)1);writer.Write((short)32);
     writer.Write((int)ms.Length);writer.Write(offset);
     long pos=writer.BaseStream.Position;writer.BaseStream.Position=offset;writer.Write(ms.ToArray());offset+=(int)ms.Length;writer.BaseStream.Position=pos;
    }
   }
  }
 }
}
