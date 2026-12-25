Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;using System.Drawing;using System.Drawing.Imaging;using System.Runtime.InteropServices;
public static class Grade{ public static Bitmap Run(string p){ var s=new Bitmap(p); int w=s.Width,h=s.Height; var b=new Bitmap(w,h,PixelFormat.Format32bppArgb); using(var g=Graphics.FromImage(b)) g.DrawImage(s,0,0,w,h); s.Dispose();
 var d=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb); var a=new byte[d.Stride*h]; Marshal.Copy(d.Scan0,a,0,a.Length);
 for(int i=0;i<a.Length;i+=4){ if(a[i+3]<128){a[i]=26;a[i+1]=18;a[i+2]=12;a[i+3]=255;continue;} double B=a[i]/255.0,G=a[i+1]/255.0,R=a[i+2]/255.0; double L=.3*R+.59*G+.11*B; R=L+(R-L)*.92;G=L+(G-L)*.92;B=L+(B-L)*.92;
  R=Math.Pow(R*1.18,1.12)*.80;G=Math.Pow(G*1.18,1.12)*.86;B=Math.Pow(B*1.18,1.12)*1.0+.012; a[i]=(byte)Math.Min(255,B*255);a[i+1]=(byte)Math.Min(255,G*255);a[i+2]=(byte)Math.Min(255,R*255);a[i+3]=255;}
 Marshal.Copy(a,0,d.Scan0,a.Length); b.UnlockBits(d); return b; } }
'@
# 25 Dec: after the bridge command "minimap-bake": city_raw.png -> dark grade -> Assets/Resources/NewCityMap/CityMinimap.png (update CityMinimapPicture X0..Y1 from bake.txt if PLANE changed)
[Grade]::Run('D:\HooliganManager_Version2\Artifacts\NewCity\Minimap\city_raw.png').Save('D:\HooliganManager_Version2\Artifacts\NewCity\Minimap\city_dark.png')
$r='D:\HooliganManager_Version2\'; $s=New-Object System.Drawing.Bitmap ($r+'Artifacts\NewCity\Minimap\city_dark.png')
$b=New-Object System.Drawing.Bitmap 4096,4096,([System.Drawing.Imaging.PixelFormat]::Format24bppRgb); $g=[System.Drawing.Graphics]::FromImage($b); $g.InterpolationMode='HighQualityBicubic'; $g.PixelOffsetMode='HighQuality'
$ia=New-Object System.Drawing.Imaging.ImageAttributes; $ia.SetWrapMode('TileFlipXY')
$g.DrawImage($s,(New-Object System.Drawing.Rectangle 0,0,4096,4096),0,0,$s.Width,$s.Height,'Pixel',$ia)
[IO.Directory]::CreateDirectory($r+'Assets\Resources\NewCityMap')|Out-Null
$b.Save($r+'Assets\Resources\NewCityMap\CityMinimap.png'); "$($s.Width)x$($s.Height)"
