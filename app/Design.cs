using System.Drawing.Drawing2D;
class SoftButton:Button{
 public string Glyph="";
 public bool Active;
 public int Navigation=-1;
 void DrawNavigation(Graphics g,Color color){
  var state=g.Save();
  g.TranslateTransform(Width/2f,Height/2f);
  using var pen=new Pen(color,1.65f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
  using var path=new GraphicsPath(FillMode.Alternate);
  if(Navigation==0){
   pen.Width=Active?3:2;
   for(int y=-6;y<=6;y+=6)g.DrawLine(pen,-9,y,9,y);
  }else{
   PointF[] vertices=Navigation==1
    ?[new(-11,0),new(0,-11),new(11,0),new(8,0),new(8,9),new(2.5f,9),new(2.5f,3),new(-2.5f,3),new(-2.5f,9),new(-8,9),new(-8,0)]
    :[new(-5.4f,-9),new(5.4f,-9),new(10.7f,0),new(5.4f,9),new(-5.4f,9),new(-10.7f,0)];
   for(int i=0;i<vertices.Length;i++){
    var v=vertices[i];
    PointF Toward(int offset){
     var next=vertices[(i+offset+vertices.Length)%vertices.Length];
     float dx=next.X-v.X,dy=next.Y-v.Y;
     float t=Math.Min(.45f,(Navigation==1?1.8f:2.4f)/MathF.Sqrt(dx*dx+dy*dy));
     return new(v.X+t*dx,v.Y+t*dy);
    }
    path.AddBezier(Toward(-1),v,v,Toward(1));
   }
   path.CloseFigure();
   if(Navigation==2)path.AddEllipse(-3.7f,-3.7f,7.4f,7.4f);
   if(Active){g.FillPath(Brushes.White,path);pen.Width=.8f;}
   g.DrawPath(pen,path);
  }
  g.Restore(state);
 }
 bool over;
 public SoftButton(){
  DoubleBuffered=true;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
  Cursor=Cursors.Hand;UseMnemonic=false;Font=new Font("Segoe UI Semibold",10);
 }
 protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
 protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();base.OnMouseLeave(e);}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
  using var path=new GraphicsPath();
  path.AddRoundedRectangle(new Rectangle(0,0,Width-1,Height-1),new Size(12,12));
  Color bg=BackColor;
  if(over&&Enabled)bg=bg==Color.White?Color.FromArgb(229,229,229):Color.FromArgb(61,61,61);
  using var brush=new SolidBrush(bg);g.FillPath(brush,path);
  Color fg=Enabled?ForeColor:Color.Gray;
  const TextFormatFlags flags=TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.EndEllipsis;
  int shift=0;
  if(Navigation>=0)DrawNavigation(g,fg);
  else if(Glyph=="\uE72C"){
   using var pen=new Pen(fg,1.7f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
   g.TranslateTransform(Width/2f,Height/2f);
   g.DrawArc(pen,-7,-7,14,14,-20,332);
   g.DrawLines(pen,new PointF[]{new(-.5f,-5.2f),new(4.7f,-5.2f),new(4.7f,-10.4f)});
   g.ResetTransform();
  }else if(Glyph!=""){
   using var icons=new Font("Segoe MDL2 Assets",12);
   int n=Text.Length==0?0:TextRenderer.MeasureText(Text,Font).Width;
   shift=Text==""?0:24;
   TextRenderer.DrawText(g,Glyph,icons,new Rectangle(Text.Length==0?(Width-22)/2:(Width-n-shift)/2-1,0,22,Height),fg,flags|TextFormatFlags.NoPadding);
  }
  TextRenderer.DrawText(g,Text,Font,new Rectangle(shift,0,Width-shift,Height),fg,flags);
  if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new(6,6,Width-12,Height-12));
 }
}
class FeedCard:Panel{
 readonly Feed item;
 readonly bool active;
 readonly string note;
 int descHeight;
 public FeedCard(Feed feed,bool selected,Action select,Action refresh,Action remove){
  DoubleBuffered=true;item=feed;active=selected;Cursor=Cursors.Hand;Width=400;Margin=new(3,8,3,6);
  BackColor=Color.FromArgb(36,36,36);
  note=string.IsNullOrWhiteSpace(item.Note)?"Нет описания":item.Note.Trim();
  Font=new Font("Segoe UI",10);
  void Fit(){
   descHeight=TextRenderer.MeasureText(note,Font,new Size(Math.Max(60,Width-36),0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl).Height;
   Height=descHeight+178;
  }
  Resize+=(_,_)=>Fit();Fit();
  Click+=(_,_)=>select();
  void Tool(string glyph,string label,int right,Action click){
   var b=new SoftButton{Glyph=glyph,AccessibleName=label,BackColor=BackColor,ForeColor=Color.Silver,Bounds=new(Width-right,14,32,32),Anchor=AnchorStyles.Top|AnchorStyles.Right};
   b.Click+=(_,_)=>click();Controls.Add(b);
   var tip=new ToolTip();tip.SetToolTip(b,label);b.Disposed+=(_,_)=>tip.Dispose();
  }
  Tool("\uE72C","Обновить",84,refresh);Tool("\uE74D","Удалить",48,remove);
  AccessibleName=item.Title;TabStop=true;
 }
 protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode is Keys.Space or Keys.Enter)OnClick(EventArgs.Empty);base.OnKeyDown(e);}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
  using var path=new GraphicsPath();path.AddRoundedRectangle(new Rectangle(1,1,Width-3,Height-3),new Size(15,15));
  using var pen=new Pen(active||Focused?Color.FromArgb(184,184,184):Color.FromArgb(67,67,67));
  using var bg=new SolidBrush(BackColor);g.FillPath(bg,path);g.DrawPath(pen,path);
  using var title=new Font("Segoe UI Semibold",13);using var small=new Font("Segoe UI",9);
  var muted=Color.FromArgb(174,174,174);var data=item.Details();
  const TextFormatFlags line=TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter;
  void Print(string t,Font font,int top,int width,Color color,bool right=false)=>TextRenderer.DrawText(g,t,font,new Rectangle(18,top,width,24),color,line|(right?TextFormatFlags.Right:0));
  Print(item.Title,title,16,Width-108,Color.White);
  Print(data.Expiry,small,41,Width-36,muted);
  TextRenderer.DrawText(g,note,Font,new Rectangle(18,76,Width-36,descHeight+2),Color.Gainsboro,TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl);
  int y=Height-88;
  Print("Трафик",small,y,62,muted);Print(data.Traffic,small,y,Width-36,Color.White,true);
  g.FillRectangle(Brushes.DimGray,20,y+30,Width-40,3);
  if(data.Fraction>0)g.FillRectangle(Brushes.White,20,y+30,(float)((Width-40)*data.Fraction),3);
  Print($"Автообновление: {item.Hours} ч",small,y+45,230,muted);
  Print((Width<320?"× ":"Серверов: ")+item.Servers.Count,small,y+45,Width-36,Color.Silver,true);
 }
}
class Switch:CheckBox{
 public Switch(){DoubleBuffered=true;Cursor=Cursors.Hand;}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
  TextRenderer.DrawText(g,Text,Font,new Rectangle(0,0,Width-50,Height),Enabled?Color.Gainsboro:Color.Gray,TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl);
  int y=Height/2-10;
  using var p=new GraphicsPath();p.AddRoundedRectangle(new Rectangle(Width-40,y,38,20),new Size(10,10));
  g.FillPath(Checked?Brushes.White:Brushes.DimGray,p);
  g.FillEllipse(Checked?Brushes.Black:Brushes.White,Width-(Checked?19:37),y+3,14,14);
  if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
 }
}
sealed class Bubble:Panel{
 public Bubble(){DoubleBuffered=true;BackColor=Color.FromArgb(43,43,43);Anchor=AnchorStyles.None;Margin=Padding.Empty;}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
  using var path=new GraphicsPath();
  path.AddRoundedRectangle(new Rectangle(0,0,Width-1,Height-1),new Size(26,26));
  using var brush=new SolidBrush(BackColor);
  using var outline=new Pen(Color.FromArgb(60,60,60));
  g.FillPath(brush,path);g.DrawPath(outline,path);
 }
}
sealed class TrayRenderer:ToolStripProfessionalRenderer{
 public TrayRenderer(){RoundedEdges=false;}
 protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)=>e.Graphics.Clear(Color.Black);
 protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)=>e.Graphics.DrawRectangle(Pens.DimGray,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
 protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
  if(e.Item.Selected)e.Graphics.FillRectangle(Brushes.DimGray,2,1,e.Item.Width-4,e.Item.Height-2);
 }
 protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
  e.TextColor=e.Item.Enabled?Color.White:Color.Gray;base.OnRenderItemText(e);
 }
}

sealed class ModeSelector:Panel{
 readonly SoftButton[] buttons=new SoftButton[3];
 int selected;
 [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
 internal int Selected{
  get=>selected;
  set{
   selected=value;
   for(int i=0;i<3;i++){
    buttons[i].BackColor=i==value?Color.White:BackColor;
    buttons[i].ForeColor=i==value?Globe.Bg:Color.Gainsboro;
    buttons[i].AccessibleDescription=i==value?"Выбрано":"";
   }
  }
 }
 public ModeSelector(int selected,Action<int> change){
  DoubleBuffered=true;Height=46;BackColor=Color.FromArgb(43,43,43);
  string[] names=["TUN","Прокси","TUN + прокси"];
  for(int i=0;i<3;i++){
   int index=i;
   var b=buttons[i]=new SoftButton{Text=names[i],AccessibleName=names[i]};
   b.Click+=(_,_)=>change(index);Controls.Add(b);
  }
  Selected=selected;
  Resize+=(_,_)=>Arrange();Arrange();
 }
 void Arrange(){
  buttons[2].Text=Width<355?"Оба":"TUN + прокси";
  for(int i=0;i<3;i++){
   int left=(Width-8)*i/3,right=(Width-8)*(i+1)/3;
   buttons[i].Bounds=new Rectangle(left+4,4,right-left,Height-8);
  }
  using var outline=new GraphicsPath();
  outline.AddRoundedRectangle(ClientRectangle,new Size(18,18));
  var previous=Region;Region=new Region(outline);previous?.Dispose();
 }
}
