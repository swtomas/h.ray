using System.Drawing.Drawing2D;
using System.Numerics;
using static System.Math;

class Globe:Control{
 public static readonly Color Bg=Color.FromArgb(25,25,25);
 protected virtual int ViewHeight=>Height;
 const double Rad=PI/180,IdleLat=0,Flight=1050,Wave=1085;
 record Land(string Code,double X,double Y,List<Vector3[]> Rings);
 record struct Camera(double Lon,double Lat,double Roll);
 record struct Dot(Vector3 Position,double Delay,Color Color);
 readonly List<Land> lands=new();
 readonly List<Dot> fill=new();
 readonly System.Windows.Forms.Timer tick=new(){Interval=15};
 readonly Stopwatch time=Stopwatch.StartNew();
 Camera source=new(12,IdleLat,0),target;
 Land selected;
 bool focusing,returning;
 double reverseFrom;
 readonly List<Vector3[]> levels=new();

 bool dragging;
 Point grab;
 Camera grabbed;
 int[] pixels,basePixels;
 Bitmap frame;
 GCHandle pin;
 bool prepared;
 float baseStep;
 // Arc lengths in model space keep the same points attached to the globe.
 void BuildLevels(){
  float spacing=Step/(.47f*Min(Width,ViewHeight));
  if(baseStep==spacing)return;
  baseStep=spacing;levels.Clear();
  var seen=new HashSet<(int,int,int)>();
  {
   var dots=new List<Vector3>();
   seen.Clear();
   foreach(var land in lands)foreach(var ring in land.Rings){
    float next=0f;
    for(int i=1;i<ring.Length;i++){
     var a=ring[i-1];var b=ring[i];float len=Vector3.Distance(a,b);
     if(len==0)continue;
     for(;next<len;next+=spacing){
      var v=Vector3.Normalize(Vector3.Lerp(a,b,next/len));
      var cell=v*(1.3f/spacing);
      if(seen.Add(((int)Round(cell.X),(int)Round(cell.Y),(int)Round(cell.Z))))dots.Add(v);
     }
     next-=len;
    }
   }
   levels.Add(dots.ToArray());
  }
 }
 internal void CheckDrag(){
  var start=Current(time.ElapsedMilliseconds);
  OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,Width/2,ViewHeight/2,0));
  OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,Width/2+40,ViewHeight/2+10,0));
  if(!dragging||Math.Abs(source.Lon-start.Lon)<10||source.Lat<=start.Lat)throw new Exception("Globe drag failed");
  OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,Width/2+40,ViewHeight/2+10,0));
  if(dragging||Math.Abs(Current(900).Lat-(focusing?target.Lat:0))>.001)throw new Exception("Globe release failed");
 }
 protected override void OnMouseDown(MouseEventArgs e){
  base.OnMouseDown(e);
  if(e.Button!=MouseButtons.Left||holding)return;
  var cam=Current(time.ElapsedMilliseconds);
  if(Pow(e.X-Width*.5,2)+Pow(e.Y-ViewHeight*.5,2)>Pow(Min(Width,ViewHeight)*.48,2))return;
  Capture=true;dragging=true;grab=e.Location;grabbed=source=cam;
  following=focusing;prepared=false;tick.Start();returning=false;Cursor=Cursors.SizeAll;time.Restart();
 }
 protected override void OnMouseMove(MouseEventArgs e){
  base.OnMouseMove(e);if(!dragging)return;
  double speed=135.0/Max(1,Min(Width,ViewHeight));
  source=grabbed with{Lon=grabbed.Lon-(e.X-grab.X)*speed,Lat=Clamp(grabbed.Lat+(e.Y-grab.Y)*speed,-85,85)};
  Invalidate();
 }
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(dragging)Capture=false;}
 protected override void OnMouseCaptureChanged(EventArgs e){
  base.OnMouseCaptureChanged(e);if(!dragging||Capture)return;
  dragging=false;Cursor=Cursors.Default;time.Restart();
 }
 float Step=>Clamp(Min(Width,ViewHeight)/82f,3.2f,6f);
 static Vector3 Unit(double lon,double lat){
  double c=Cos(lat*Rad);
  return new((float)(Sin(lon*Rad)*c),(float)Sin(lat*Rad),(float)(Cos(lon*Rad)*c));
 }
 static Matrix4x4 Rotation(double lon,double lat)=>
  Matrix4x4.CreateRotationY((float)(-lon*Rad))*Matrix4x4.CreateRotationX((float)(lat*Rad));
 public Globe(){
  DoubleBuffered=true;BackColor=Bg;
  using var map=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"world.json")));
  foreach(var feature in map.RootElement.GetProperty("features").EnumerateArray()){
   var p=feature.GetProperty("properties");
   var land=new Land(p.GetProperty("ISO_A2_EH").GetString(),p.GetProperty("LABEL_X").GetDouble(),p.GetProperty("LABEL_Y").GetDouble(),new());
   var g=feature.GetProperty("geometry");var coords=g.GetProperty("coordinates");
   void Polygon(JsonElement polygon){
    foreach(var ring in polygon.EnumerateArray())land.Rings.Add(ring.EnumerateArray().Select(v=>Unit(v[0].GetDouble(),v[1].GetDouble())).ToArray());
   }
   if(g.GetProperty("type").GetString()=="Polygon")Polygon(coords);else foreach(var poly in coords.EnumerateArray())Polygon(poly);
   lands.Add(land);
  }
  tick.Tick+=(_,_)=>{
   if(!Visible||FindForm()?.WindowState==FormWindowState.Minimized)return;
   Invalidate();
   if(focusing&&!route&&time.ElapsedMilliseconds>Flight+Wave)tick.Stop();
  };
  VisibleChanged+=(_,_)=>{if(Visible){tick.Start();Invalidate();}else tick.Stop();};
  tick.Start();
 }
 void ClearMap(){prepared=false;fill.Clear();}
 void ReleaseFrame(){frame?.Dispose();frame=null;if(pin.IsAllocated)pin.Free();pixels=basePixels=null;ClearMap();}
 protected override void OnResize(EventArgs e){base.OnResize(e);ReleaseFrame();Invalidate();}
 protected override void Dispose(bool disposing){if(disposing){tick.Dispose();ReleaseFrame();}base.Dispose(disposing);}
 static double Smooth(double x){x=Clamp(x,0,1);return x*x*(3-2*x);}
 Camera Current(double ms){
  if(dragging||holding)return source;
  if(!focusing&&!returning)return source with{Lon=source.Lon+ms*.0046,Lat=source.Lat*(1-Smooth(ms/580)),Roll=source.Roll*(1-Smooth(ms/580))};
  var move=focusing?ms:Max(0,ms-reverseFrom/1.55);
  var pan=Smooth(move/(focusing?800:675));
  
  if(returning&&move>=720)return target with{Lon=target.Lon+(move-720)*.0046};
  return new(source.Lon+IEEERemainder(target.Lon-source.Lon,360)*pan,
   source.Lat+(target.Lat-source.Lat)*pan,source.Roll+(target.Roll-source.Roll)*pan);
 }
 Matrix4x4 routeBasis;
 bool route,holding,following;
 Vector3? home;
 public void SetOrigin((double Lon,double Lat) p){home=Unit(p.Lon,p.Lat);Invalidate();}
 public void Hold(){
  if(!focusing||holding)return;
  if(dragging)Capture=false;
  reverseFrom=following?Wave:Clamp((time.ElapsedMilliseconds-Flight)*1.25,0,Wave);
  source=Current(time.ElapsedMilliseconds);holding=true;following=false;
  time.Restart();tick.Start();
 }
 float halfSpan;
 public void FocusCountry(string code,double lon,double lat,(double Lon,double Lat)? origin=null){
  if(dragging)Capture=false;
  source=Current(time.ElapsedMilliseconds);
  holding=following=false;if(origin is {} pos)SetOrigin(pos);
  selected=lands.Find(l=>l.Code==code);
  Vector3 end=Unit(lon,lat),start=home??end;
  route=home.HasValue;
  // The midpoint faces the viewer. Rotate the projected great circle onto the horizontal axis.
  var mid=start+end;
  if(mid.LengthSquared()<1e-10f)mid=Vector3.Cross(end,Abs(end.Y)<.9?Vector3.UnitY:Vector3.UnitX);
  mid=Vector3.Normalize(mid);
  double cx=Atan2(mid.X,mid.Z)/Rad,cy=Asin(Clamp(mid.Y,-1,1))/Rad;
  var delta=Vector3.Transform(end-start,Rotation(cx,cy));
  halfSpan=delta.Length()*.5f;
  double roll=halfSpan<.0001?0:-Atan2(delta.Y,delta.X);
  roll=IEEERemainder(roll,PI);
  if(delta.X*Cos(roll)-delta.Y*Sin(roll)<0)halfSpan=-halfSpan;
  routeBasis=Matrix4x4.Transpose(Rotation(cx,cy)*Matrix4x4.CreateRotationZ((float)roll));
  target=new(cx,cy,roll);focusing=true;returning=false;
  time.Restart();ClearMap();tick.Start();Invalidate();
 }
 public void Reset(){
  if(!focusing)return;
  var ms=time.ElapsedMilliseconds;
  source=Current(ms);
  reverseFrom=holding?0:following?Wave:Clamp((ms-Flight)*1.25,0,Wave);
  holding=following=false;
  target=new(source.Lon+8,IdleLat,0);returning=true;focusing=false;
  time.Restart();tick.Start();Invalidate();
 }
 static Bitmap Flag(string code){
  if(code?.Length!=2)return null;
  var f=Path.Combine(AppContext.BaseDirectory,"flags",$"{0x1f1e6+code[0]-'A':x}-{0x1f1e6+code[1]-'A':x}.png");
  return File.Exists(f)?new Bitmap(f):null;
 }
 static Color Sample(Bitmap flag,float u,float v){
  if(flag==null)return Color.White;
  // Twemoji has transparent margins above and below the cloth.
  var c=flag.GetPixel(Clamp((int)(u*64),2,61),Clamp(8+(int)(v*48),10,53));
  if(c.A<100)return Color.White;
  return Color.FromArgb(Max(30,(int)c.R),Max(30,(int)c.G),Max(30,(int)c.B));
 }
 // Antialiased subpixel splats into one reusable 32-bit surface.
 void PaintDot(float x,float y,float radius,float opacity,int color,int w,int h){
  int x0=Max(0,(int)(x-radius-.5f)),x1=Min(w-1,(int)(x+radius+.5f));
  int y0=Max(0,(int)(y-radius-.5f)),y1=Min(h-1,(int)(y+radius+.5f));
  for(int j=y0;j<=y1;j++)for(int i=x0;i<=x1;i++){
   float dx=i-x,dy=j-y;
   int a=(int)(Clamp(radius+.5f-MathF.Sqrt(dx*dx+dy*dy),0,1)*opacity*256);
   if(a<=0)continue;
   int k=j*w+i,prev=pixels[k],b=256-a;
   int rb=(((prev&0xff00ff)*b+(color&0xff00ff)*a)>>8)&0xff00ff;
   int green=(((prev&0xff00)*b+(color&0xff00)*a)>>8)&0xff00;
   pixels[k]=unchecked((int)0xff000000)|rb|green;
  }
 }
 void DrawSphere(Camera camera,bool settled){
  int w=Width,h=ViewHeight;
  float cx=w*.5f,cy=h*.5f,r=(float)(Min(cx,cy)*.94),step=Step;
  var rot=Rotation(camera.Lon,camera.Lat)*Matrix4x4.CreateRotationZ((float)camera.Roll);
  Array.Fill(pixels,Bg.ToArgb());
  if(r<MathF.Sqrt(cx*cx+cy*cy)+1){
   float glow=Clamp(21-(r/Min(cx,cy)-1)*35,0,21);
   for(int j=Max(0,(int)(cy-r-2));j<Min(h,cy+r+2);j++){
    float dy=j-cy;
    for(int i=Max(0,(int)(cx-r-2));i<Min(w,cx+r+2);i++){
     float dx=i-cx,d=MathF.Sqrt(dx*dx+dy*dy);
     if(d>r+1)continue;
     float light=glow*Max(0,1-(d+.16f*dx+.22f*dy)/r);
     int gray=(int)(25+light+100*Max(0,1-Abs(d-r)));
     pixels[j*w+i]=unchecked((int)0xff000000)|gray*0x010101;
    }
   }
  }
  {
   foreach(var v in levels[0]){
    var pos=Vector3.Transform(v,rot);if(pos.Z<=0)continue;
    float x=cx+pos.X*r,y=cy-pos.Y*r;
    if(x<0||y<0||x>=w||y>=h)continue;
    float fade=Min(1,Min(Min(x,w-x),Min(y,h-y))/20);
    float depth=Min(1,pos.Z*7)*(.34f+.66f*pos.Z);
    PaintDot(x,y,step*.31f,fade*depth,0xb4b7bc,w,h);
   }
  }
  if(!settled||selected==null||fill.Count>0)return;
  rot=Rotation(selected.X,selected.Y);
  var inverse=Matrix4x4.Transpose(rot);
  using var shape=new GraphicsPath(FillMode.Alternate);
  foreach(var ring in selected.Rings){
   var projected=ring.Select(v=>Vector3.Transform(v,rot)).ToArray();
   if(projected.Length>=3&&projected.All(p=>p.Z>0))shape.AddPolygon(projected.Select(p=>new PointF(cx+r*p.X,cy-r*p.Y)).ToArray());
  }
  if(shape.PointCount==0)return;
  var box=RectangleF.Intersect(shape.GetBounds(),new RectangleF(0,0,w,h));
  using var flag=Flag(selected.Code);
  double far=1;
  using var region=new Region(shape);
  using var identity=new Matrix();
  foreach(var span in region.GetRegionScans(identity)){
   var clip=RectangleF.Intersect(box,span);
   float Snap(float v,float origin)=>origin+step*(.5f+MathF.Ceiling((v-origin)/step-.5f));
   for(float y=Snap(clip.Top,box.Top);y<clip.Bottom;y+=step)
   for(float x=Snap(clip.Left,box.Left);x<clip.Right;x+=step){
    float u=(x-cx)/r,v=(cy-y)/r;
    if(u*u+v*v>=1)continue;
    var point=Vector3.Transform(new Vector3(u,v,MathF.Sqrt(1-u*u-v*v)),inverse);
    double d=Sqrt(Pow(x-cx,2)+Pow(y-cy,2));far=Max(far,d);
    fill.Add(new(point,d,Sample(flag,(x-box.Left)/box.Width,(y-box.Top)/box.Height)));
   }
  }
  for(int i=0;i<fill.Count;i++)fill[i]=fill[i] with{Delay=fill[i].Delay/far*680};
 }
 void DrawRoute(Camera camera,double elapsed){
  int w=Width,h=ViewHeight;
  float cx=w*.5f,cy=h*.5f,r=Min(w,h)*.47f;
  var rot=Rotation(camera.Lon,camera.Lat)*Matrix4x4.CreateRotationZ((float)camera.Roll);
  void Marker(Vector3 v,float size){
   float x=cx+r*v.X,y=cy-r*v.Y;
   PaintDot(x,y,13*size,.20f,0x228aff,w,h);
   PaintDot(x,y,6*size,1,0x111e33,w,h);
   PaintDot(x,y,5*size,1,0x2698ff,w,h);
   PaintDot(x,y,2.4f*size,1,0xf5fbff,w,h);
  }
  float reveal=(float)Smooth(elapsed/640);
  if(route&&reveal>0){
   var transform=routeBasis*rot;
   float angle=MathF.Asin(Clamp(halfSpan,-1,1));
   Vector3 At(float t){
    float a=angle*(2*t-1);
    return Vector3.Transform(new Vector3(MathF.Sin(a),0,MathF.Cos(a)),transform);
   }
   float wave=1-Abs(1-(float)(elapsed/3400%2));
   float length=Abs(halfSpan)*r*2;
   // Lift short routes into a loop without moving either geographic endpoint.
   float lift=Clamp(1-length/42,0,1);
   int count=Max(3,(int)Round((length+lift*94)/4.7f));
   for(int i=1;i<count;i++){
    float t=(float)i/count;if(t>reveal)break;
    var pt=At(t);if(pt.Z<0)continue;
    float x=cx+r*pt.X,y=cy-r*pt.Y,pulse=MathF.Exp(-85*(t-wave)*(t-wave));
    x-=MathF.CopySign(14*lift,halfSpan)*MathF.Sin(2*MathF.PI*t);
    y-=17*lift*(1-MathF.Cos(2*MathF.PI*t));
    PaintDot(x,y,4+4*pulse,.12f+.12f*pulse,0x007aff,w,h);
    PaintDot(x,y,1.8f+.55f*pulse,1,0x238bff,w,h);
    PaintDot(x,y,2.25f,pulse,0xc3f5ff,w,h);
   }
   var end=At(1);if(end.Z>=0&&reveal>.8f)Marker(end,(reveal-.8f)*5);
  }
  if(home is {} location){
   var pos=Vector3.Transform(location,rot);
   if(pos.Z>=0)Marker(pos,1);
  }
 }
 protected override void OnPaint(PaintEventArgs e){
  if(Width<=0||ViewHeight<=0)return;
  if(frame==null){
   BuildLevels();pixels=new int[Width*ViewHeight];basePixels=new int[pixels.Length];
   pin=GCHandle.Alloc(pixels,GCHandleType.Pinned);
   frame=new Bitmap(Width,ViewHeight,Width*4,System.Drawing.Imaging.PixelFormat.Format32bppPArgb,pin.AddrOfPinnedObject());
  }
  var ms=time.ElapsedMilliseconds;
  var camera=Current(ms);
  double elapsed=holding?reverseFrom-ms*4.5:following?Wave+ms:focusing?(ms-Flight)*1.25:reverseFrom-ms*1.55;
  bool settled=(focusing||returning)&&elapsed>=0;
  bool moving=following&&(dragging||ms<820);
  if(holding&&elapsed<0)settled=true;
  if(moving||!settled||!prepared){
   prepared=false;DrawSphere(camera,settled&&elapsed>=0);
   if(settled&&!moving){pixels.CopyTo(basePixels,0);prepared=true;}
  }else basePixels.CopyTo(pixels,0);
  float step=Step;
  var view=Rotation(camera.Lon,camera.Lat)*Matrix4x4.CreateRotationZ((float)camera.Roll);
  float r=Min(Width,ViewHeight)*.47f;
  if(settled&&elapsed>=0)foreach(var pt in fill){
   double t=Clamp((elapsed-pt.Delay)/405,0,1);
   if(t<=0)continue;
   float radius=step*.33f*(float)(1-Pow(1-t,3)+.58*Sin(t*PI));
   float hop=(float)(Sin(t*PI)*step*1.7);
   var pos=Vector3.Transform(pt.Position,view);
   if(pos.Z<=0)continue;
   float x=Width*.5f+r*pos.X,y=ViewHeight*.5f-r*pos.Y-hop;
   PaintDot(x,y,radius,Min(1,pos.Z*7),pt.Color.ToArgb(),Width,ViewHeight);
  }
  DrawRoute(camera,settled?elapsed:0);
  e.Graphics.Clear(Bg);e.Graphics.DrawImageUnscaled(frame,0,0);
 }
}
static class Flags{
 public static (Image,string) Split(string title){
  int i=0;
  foreach(var r in title.EnumerateRunes()){
   if(r.Value is >=0x1f1e6 and <=0x1f1ff && i+4<=title.Length && char.IsSurrogatePair(title,i+2)){
    var file=Path.Combine(AppContext.BaseDirectory,"flags",$"{r.Value:x}-{char.ConvertToUtf32(title,i+2):x}.png");
    if(File.Exists(file))return(Image.FromFile(file),title.Remove(i,4).Trim());
   }
   i+=r.Utf16SequenceLength;
  }
  return(null,title);
 }
}
