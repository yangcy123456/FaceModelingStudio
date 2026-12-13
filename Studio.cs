using Microsoft.Win32;
using System.Diagnostics;
using System.Windows.Controls.Primitives;
namespace CharacterStudio;
sealed class Studio:Window {
 internal readonly Grid shell=new();
 internal readonly GraphSurface surface=new();
 internal Draft doc;
 readonly Library db;
 JsonObject Meta=>doc.Graph["extra"]!["person"]!.AsObject();
 static SolidColorBrush B(string hex){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;b.Freeze();return b;}
 static readonly Brush ink=B("#203A3C"),quiet=B("#597174"),paper=B("#F4F5EF"),teal=B("#176653"),line=B("#DAE2DB"),night=B("#13232B"),mint=B("#A5E5CC");
 readonly StackPanel nav=H(),tools=H(),panel=new(){Margin=new(18)},archive=new(){Margin=new(30,18,30,22)};
 readonly ScrollViewer inspector=new(){Background=paper,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
 readonly ScrollViewer profile=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=paper};
 readonly Grid edit=new();
 readonly TextBlock location=T("",13,true),status=T("",12),person=T("",14,true),revision=T("",12),progress=T("",12);
 readonly Border strip=new(){Background=B("#1A2D36"),Padding=new(18,10,18,12)};
 readonly Button chooser;
 bool info;
 static StackPanel H()=>new(){Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
 static TextBlock T(string text,double size=14,bool bold=false,Brush? brush=null)=>new(){Text=text,FontSize=size,Foreground=brush??ink,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
 static void Dock(DockPanel p,UIElement o,Dock side){DockPanel.SetDock(o,side);p.Children.Add(o);}
 static void Put(Grid g,UIElement o,int row,int col=0){Grid.SetRow(o,row);Grid.SetColumn(o,col);g.Children.Add(o);}
 static Button Btn(string label,Action action,bool main=false){
  var b=new Button{Content=label,Background=main?teal:Brushes.White,Foreground=main?Brushes.White:ink,BorderBrush=main?teal:line,BorderThickness=new(1),Padding=new(12,6,12,6),Margin=new(3,0,3,0),FontSize=13,MinHeight=32,Cursor=Cursors.Hand,VerticalAlignment=VerticalAlignment.Center};
  b.Click+=(_,_)=>action();return b;
 }
 static Button Dark(string label,Action action,bool main=false){
  var b=Btn(label,action);b.Background=main?mint:B("#233B44");b.Foreground=main?night:Brushes.White;b.BorderThickness=new(0);return b;
 }
 static void Section(Panel p,string title){var n=T(title,16,true);n.Margin=new(0,14,0,8);p.Children.Add(n);}
 static void Note(Panel p,string title){var n=T(title,12,false,quiet);n.Margin=new(0,6,0,7);p.Children.Add(n);}
 internal Studio(Library lib,Draft item){
  db=lib;doc=item;Title="人物工作台";Width=Math.Min(1560,SystemParameters.WorkArea.Width);Height=Math.Min(940,SystemParameters.WorkArea.Height);
  MinWidth=990;MinHeight=620;WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=paper;FontFamily=new("Microsoft YaHei UI");UseLayoutRounding=true;
  foreach(int h in new[]{62,49,0,-1,30})shell.RowDefinitions.Add(new(){Height=h<0?GridLength.Auto:h==0?new(1,GridUnitType.Star):new(h)});
  shell.Background=paper;Content=shell;var bar=new DockPanel{Background=night,LastChildFill=false};Put(shell,bar,0);
  var brand=H();brand.Margin=new(20,0,20,0);
  var logo=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 6,29 C -2,20 1,1 15,1 C 25,1 29,8 29,15 L 32,20 L 28,21 Q 27,29 22,29 L 17,29 M 8,26 C 7,21 11,15 15,13 C 19,11 20,7 20,4 M 19,17 L 24,17"),Stroke=mint,StrokeThickness=2.1,Width=35,Height=32,Margin=new(0,0,10,0)};
  brand.Children.Add(logo);brand.Children.Add(T("人物工作台",20,true,Brushes.White));Dock(bar,brand,System.Windows.Controls.Dock.Left);
  chooser=Dark("",Choose);person.Foreground=Brushes.White;chooser.Content=person;Dock(bar,chooser,System.Windows.Controls.Dock.Left);
  nav.Margin=new(16,0,0,0);Dock(bar,nav,System.Windows.Controls.Dock.Left);
  var acts=H();acts.Margin=new(0,0,15,0);
  acts.Children.Add(Dark("＋ 新建人物",()=>NewPerson(false)));acts.Children.Add(Dark("另存副本",()=>NewPerson(true)));acts.Children.Add(Dark("保存修订",Save,true));Dock(bar,acts,System.Windows.Controls.Dock.Right);
  var toolbar=new DockPanel{Background=paper,LastChildFill=true};Put(shell,toolbar,1);tools.Margin=new(0,0,13,0);Dock(toolbar,tools,System.Windows.Controls.Dock.Right);
  location.Margin=new(20,0,0,0);location.TextWrapping=TextWrapping.NoWrap;location.TextTrimming=TextTrimming.CharacterEllipsis;toolbar.Children.Add(location);
  edit.ColumnDefinitions.Add(new());edit.ColumnDefinitions.Add(new(){Width=new(0)});Put(shell,edit,2);Put(edit,surface,0);inspector.Content=panel;Put(edit,inspector,0,1);
  profile.Content=archive;Put(shell,profile,2);Put(shell,strip,3);
  var foot=new DockPanel{Margin=new(18,0,18,0)};Put(shell,foot,4);Dock(foot,revision,System.Windows.Controls.Dock.Right);progress.Margin=new(0,0,20,0);Dock(foot,progress,System.Windows.Controls.Dock.Right);foot.Children.Add(status);status.Foreground=quiet;
  surface.Notice=Info;var settle=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(480)};
  settle.Tick+=(_,_)=>{settle.Stop();Inspect();};
  surface.OnSelect=()=>{settle.Stop();if(surface.IsMouseOver && surface.Selected is {} hit && doc.Sub(hit.Node.S("type"))!=null && !info)settle.Start();else Inspect();};surface.OnChange=Dirty;surface.SizeChanged+=(_,_)=>{if(surface.ActualWidth>100)surface.Fit();};
  PreviewKeyDown+=(_,e)=>{
   if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.S){Save();e.Handled=true;return;}
   if(Keyboard.FocusedElement is TextBox||info)return;
   if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key is Key.Z or Key.Y)surface.Undo(e.Key==Key.Y);
   else if(e.Key==Key.Back)surface.Back();else if(e.Key==Key.F)surface.Fit();else if(e.Key==Key.Escape)Clear();else if(e.Key==Key.Delete)surface.DeleteSelected();else return;e.Handled=true;
  };
  Closing+=(_,e)=>e.Cancel=!MayLeave();ShowDoc(item);
 }
 void Info(string s)=>status.Text=s;
 void Dirty(){Update();Info("有未保存的修改    ·    Ctrl + S 保存新修订");}
 void Update(){
  person.Text=doc.Asset+"   "+Meta.S("name")+"   ·   "+Meta.S("version")+"    ▾";
  revision.Text="修订 "+doc.Revision+(doc.Dirty?"  ●":"");
  int total=0,done=0;
  void Walk(JsonObject layer,HashSet<string> seen){foreach(var n in layer.Objects("nodes")){
   if(doc.Sub(n.S("type")) is {} sub){if(seen.Add(n.S("type")))Walk(sub,seen);}
   else{total++;if(n["properties"].S("done")=="true")done++;}
  }}
  Walk(doc.Graph,new());progress.Text="已核对 "+done+" / "+total;
  location.Text=info?"人物档案   /   "+doc.Asset+"   "+Meta.S("name"):"建模管线    /    "+(doc.Trail.Count==0?"总图    ·    人脸基准 1.0":string.Join("   /   ",doc.Trail.Select(x=>doc.Sub(x).S("name"))));
 }
 internal void Save(){
  if(!doc.Dirty){Info("当前修订已保存");return;}db.Save(doc);Update();Info("保存成功    ·    "+doc.Asset+"  修订 "+doc.Revision);
 }
 bool MayLeave(){
  if(!doc.Dirty)return true;
  var pick=MessageBox.Show(this,"是否先保存当前人物的修改？","人物工作台",MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
  if(pick==MessageBoxResult.Yes)try{Save();}catch(Exception ex){Info(ex.Message);return false;}
  return pick!=MessageBoxResult.Cancel;
 }
 internal void ShowDoc(Draft d){doc=d;surface.Attach(doc);Page(false);Info("双击节点展开    ·    单击看参数与资料    ·    滚轮缩放    ·    中键平移");}
 void Choose(){
  var menu=new ContextMenu{PlacementTarget=chooser,Placement=PlacementMode.Bottom};
  foreach(string key in db.Ids()){
   var who=db.Open(key);var m=new MenuItem{Header=key+"    "+who.Graph["extra"]!["person"].S("name")+"    ·    "+who.Graph["extra"]!["person"].S("version")+"    r"+who.Revision};
   m.Click+=(_,_)=>{if(MayLeave())ShowDoc(db.Open(key));};menu.Items.Add(m);
  }
  menu.IsOpen=true;
 }
 void NewPerson(bool clone){
  if(!clone&&!MayLeave())return;
  var d=new Window{Owner=this,Title=clone?"另存人物副本":"从人脸基准新建",Width=435,Height=245,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Background=paper,FontFamily=FontFamily};
  var body=new StackPanel{Margin=new(22)};d.Content=body;body.Children.Add(T("人物名称",17,true));
  var name=new TextBox{Text=clone?Meta.S("name")+" 副本":"",Margin=new(0,10,0,6),Padding=new(7),MaxLength=32};body.Children.Add(name);
  Note(body,clone?"保留本次画布和文件引用，原稿仍保留在原修订。":"自动分配 L 编号，使用空白人脸管线。");
  var ok=Btn("创建",()=>{if(!string.IsNullOrWhiteSpace(name.Text))d.DialogResult=true;},true);ok.IsDefault=true;body.Children.Add(ok);d.Loaded+=(_,_)=>name.Focus();
  if(d.ShowDialog()==true)ShowDoc(db.Create(name.Text.Trim(),clone?doc:null));
 }
 void Clear(){doc.CurrentView.Selected.Clear();Inspect();}
 void Overview(){while(doc.Trail.Count>0)surface.Back();Clear();surface.Fit();}
 internal void Page(bool isInfo){
  info=isInfo;nav.Children.Clear();nav.Children.Add(Dark("建模管线",()=>{if(info)Page(false);else Overview();},!info));nav.Children.Add(Dark("人物档案",()=>Page(true),info));
  profile.Visibility=info?Visibility.Visible:Visibility.Collapsed;edit.Visibility=info?Visibility.Collapsed:Visibility.Visible;
  tools.Children.Clear();strip.Visibility=info?Visibility.Collapsed:Visibility.Visible;
  if(info){
   tools.Children.Add(Btn("关联参考图",()=>AddFile("gallery")));tools.Children.Add(Btn("关联模型",()=>AddFile("models")));
   tools.Children.Add(Btn("打开人物目录",()=>Reveal(db.PathFor(doc.Asset,doc.Revision))));Archive();Info("人物档案保存文件位置，不会改写原模型或原图。");
  }else{
   tools.Children.Add(Btn("总图",Overview));tools.Children.Add(Btn("上一级",surface.Back));tools.Children.Add(Btn("适应画布",surface.Fit));tools.Children.Add(Btn("＋ 步骤",()=>surface.AddStep(surface.World(new(surface.ActualWidth*.44,surface.ActualHeight*.48)))));
   tools.Children.Add(Btn("撤销",()=>surface.Undo(false)));tools.Children.Add(Btn("重做",()=>surface.Undo(true)));tools.Children.Add(Btn("导出管线",Export));tools.Children.Add(Btn("教程",Help));
   Strip();Inspect();Info("双击节点展开    ·    拖动端口连线    ·    右击输入端断线    ·    F 适应画布");
  }Update();
 }
 void Help(){
  var win=new Window{Title="人物工作台 · 入门",Owner=this,Width=550,Height=510,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=paper,FontFamily=FontFamily};
  var p=new StackPanel{Margin=new(24)};win.Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  p.Children.Add(T("从人设到交付",24,true));Section(p,"01  新建或切换人物");Note(p,"左上角切换 L 编号。「新建人物」沿用空白基准，「另存副本」保留当前参数和文件引用。");
  Section(p,"02  进入管线");Note(p,"双击阶段展开，单击步骤编辑要求、核对状态或关联资料。先定人设和彩稿，再做白模、双模修形、皮肤、五官及毛发。图片生成和三维计算由外部工具完成。");
  Section(p,"03  编辑与保存");Note(p,"滚轮缩放，中键平移，F 回到全图。拖端口接线，右击输入端断线。Ctrl + Z 撤销，Ctrl + S 保存修订。档案里的原图和模型始终按路径引用。");
  Section(p,"分享前");Note(p,"导出管线会保留自己填的备注和文件引用。对外分享空白模板，请直接使用发行包中的 Pipeline.json。");
  foreach(var name in new[]{"人物工作台教程.mp4","docs/tutorial.mp4"}){string f=Path.Combine(AppContext.BaseDirectory,name);if(File.Exists(f)){p.Children.Add(Btn("播放中文教程",()=>Process.Start(new ProcessStartInfo(f){UseShellExecute=true}),true));break;}}
  win.ShowDialog();
 }
 void Export(){
  if(MessageBox.Show(this,"导出的 JSON 含本地文件引用、人物资料和备注。分享空白管线可直接使用发行包里的 Pipeline.json。继续导出当前人物？","导出当前画布",MessageBoxButton.YesNo,MessageBoxImage.Information)!=MessageBoxResult.Yes)return;
  var dlg=new SaveFileDialog{Filter="JSON 画布|*.json",FileName=doc.Asset+"_pipeline.json"};
  if(dlg.ShowDialog(this)!=true)return;
  var output=Path.GetFullPath(dlg.FileName);
  if(output.StartsWith(Path.GetFullPath(db.Folder)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)){Info("请将导出文件保存在人物库外。");return;}
  File.WriteAllText(output,doc.Graph.ToJsonString(new System.Text.Json.JsonSerializerOptions{WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping}));Info("已导出当前画布，包含本地文件引用。");
 }

 void Field(Panel host,string label,string value,Action<string> set,bool multi=true){
  var l=T(label,12,true,quiet);l.Margin=new(0,9,0,5);host.Children.Add(l);
  var input=new TextBox{Text=value,MinHeight=32,MaxHeight=multi?175:44,Padding=new(7),BorderBrush=line,Foreground=ink,TextWrapping=multi?TextWrapping.Wrap:TextWrapping.NoWrap,AcceptsReturn=multi,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,FontSize=13};
  bool editing=false;input.LostKeyboardFocus+=(_,_)=>editing=false;
  input.TextChanged+=(_,_)=>{if(!editing){doc.Snapshot();editing=true;}doc.Dirty=true;set(input.Text);surface.InvalidateVisual();Dirty();};host.Children.Add(input);
 }
 string Full(string path)=>Path.GetFullPath(path,db.Root);
 static bool Picture(string path)=>new[]{".png",".jpeg",".jpg",".bmp",".webp"}.Contains(Path.GetExtension(path).ToLowerInvariant());
 static BitmapImage Photo(string path,int width){
  var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.DecodePixelWidth=width;b.UriSource=new Uri(path);b.EndInit();b.Freeze();return b;
 }
 void Reveal(string p){
  string path=Full(p);if(!File.Exists(path)){Info("文件已移动，请重新关联。");return;}
  Process.Start(new ProcessStartInfo("explorer.exe"){ArgumentList={"/select,",path},UseShellExecute=false});
 }
 void ViewFile(string p){
  string path=Full(p);
  if(!File.Exists(path)){Info("找不到 "+Path.GetFileName(path));return;}
  if(!Picture(path)){Reveal(path);return;}
  var img=new Image{Source=Photo(path,0),Stretch=Stretch.Uniform};
  var view=new ScrollViewer{Content=img,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
  img.MouseLeftButtonDown+=(_,_)=>{bool fit=img.Stretch==Stretch.Uniform;img.Stretch=fit?Stretch.None:Stretch.Uniform;view.HorizontalScrollBarVisibility=view.VerticalScrollBarVisibility=fit?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled;};
  new Window{Title=Path.GetFileName(path)+"   ·   单击切换原始尺寸",Owner=this,Width=Math.Min(1180,ActualWidth*.92),Height=Math.Min(840,ActualHeight*.9),Content=view,Background=night,WindowStartupLocation=WindowStartupLocation.CenterOwner}.Show();
 }
 Button Card(string label,string path,double w,double h){
  var b=Dark("",()=>ViewFile(path));b.Padding=new(0);b.Margin=new(0,0,10,0);b.ToolTip=path;
  var box=new StackPanel{Width=w};var im=new Image{Width=w,Height=h,Stretch=Stretch.Uniform,ClipToBounds=true};
  try{im.Source=Photo(Full(path),Math.Max(240,(int)w*2));}catch{im.ToolTip="图片暂不可用";}
  box.Children.Add(new Border{Height=h,Background=night,ClipToBounds=true,Child=im});var text=T(label,12,true,Brushes.White);text.Margin=new(9,4,5,5);text.TextWrapping=TextWrapping.NoWrap;text.TextTrimming=TextTrimming.CharacterEllipsis;box.Children.Add(text);b.Content=box;return b;
 }
 void Strip(){
  var row=new DockPanel();strip.Child=row;
  var label=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Width=143};
  label.Children.Add(T(doc.Asset+"   /   "+Meta.S("version"),14,true,mint));var name=T("人物参考",16,true,Brushes.White);name.Margin=new(0,4,0,7);label.Children.Add(name);var add=Dark("＋ 关联图片",()=>AddFile("gallery"));add.HorizontalAlignment=HorizontalAlignment.Left;label.Children.Add(add);Dock(row,label,System.Windows.Controls.Dock.Left);
  var reel=H();foreach(var x in Meta.Objects("gallery"))reel.Children.Add(Card(x.S("title"),x.S("path"),144,80));
  if(reel.Children.Count==0){
   foreach(var id in new[]{10,11,1,4,5,8,9}){
    var n=doc.Graph.Objects("nodes").FirstOrDefault(x=>x["id"].Num()==id);if(n==null)continue;
    var b=Dark(n.S("title"),()=>{Overview();surface.Enter(id);});b.Margin=new(0,0,8,0);reel.Children.Add(b);
   }
  }
  row.Children.Add(new ScrollViewer{Content=reel,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled});
 }
 void AddFile(string group){
  var dialog=new OpenFileDialog{Multiselect=true,Filter=group=="gallery"?"图片|*.png;*.jpg;*.jpeg;*.bmp":"模型和资料|*.blend;*.glb;*.gltf;*.fbx;*.obj;*.png;*.jpg;*.jpeg;*.md;*.json;*.txt|所有文件|*.*"};
  if(dialog.ShowDialog(this)!=true)return;doc.Snapshot();
  foreach(var f in dialog.FileNames){
   string file=Path.GetRelativePath(db.Root,f);if(file.StartsWith(".."))file=f;
   if(group=="node"){
    var ev=Meta["evidence"]!.AsObject();string path=doc.NodePath(surface.Selected!.Id);
    if(ev[path]==null)ev[path]=new JsonArray();if(!ev.A(path).Any(v=>v?.ToString()==file))ev.A(path).Add(file);
   }else if(!Meta.Objects(group).Any(x=>x.S("path")==file))Meta.A(group).Add(new JsonObject{["title"]=Path.GetFileNameWithoutExtension(f),["path"]=file});
  }
  Dirty();if(info)Archive();else{Strip();Inspect();}
 }
 void Archive(){
  archive.Children.Clear();var main=new Grid();main.ColumnDefinitions.Add(new(){Width=new(315)});main.ColumnDefinitions.Add(new());archive.Children.Add(main);
  var card=new StackPanel{Margin=new(0,0,26,0)};Put(main,card,0);card.Children.Add(T(doc.Asset+"    "+Meta.S("name"),24,true));
  Field(card,"人物名称",Meta.S("name"),v=>{Meta["name"]=v;doc.Name=v;},false);Field(card,"版本标记",Meta.S("version"),v=>Meta["version"]=v,false);
  Field(card,"人设与版本说明",Meta.S("note"),v=>Meta["note"]=v);Section(card,"模型与交付文件");Note(card,"点击文件名在资源管理器中定位。");
  foreach(var file in Meta.Objects("models").ToList()){
   var row=H();var b=Btn(file.S("title"),()=>Reveal(file.S("path")));b.MaxWidth=190;b.ToolTip=file.S("path");row.Children.Add(b);row.Children.Add(Btn("移除",()=>Remove("models",file)));row.Margin=new(0,2,0,2);card.Children.Add(row);
  }
  var right=new StackPanel();Put(main,right,0,1);right.Children.Add(T("参考与成品   /   "+Meta.A("gallery").Count,18,true));Note(right,"点击预览大图。移除仅解除关联，磁盘上的原件保留。");
  var refs=new WrapPanel();right.Children.Add(refs);
  foreach(var x in Meta.Objects("gallery").ToList()){
   var col=new StackPanel{Margin=new(0,3,0,13)};col.Children.Add(Card(x.S("title"),x.S("path"),233,166));
   var remove=Btn("移除关联",()=>Remove("gallery",x));remove.HorizontalAlignment=HorizontalAlignment.Left;remove.Margin=new(0,5,0,0);col.Children.Add(remove);refs.Children.Add(col);
  }
  if(refs.Children.Count==0)Note(right,"用上方「关联参考图」添加彩色原稿、白模图或成品照片。");profile.ScrollToTop();
 }
 void Remove(string key,JsonNode row){doc.Snapshot();Meta.A(key).Remove(row);Dirty();Archive();}
 void Inspect(){
  if(info)return;Update();var b=surface.Selected;
  edit.ColumnDefinitions[1].Width=new GridLength(b==null?0:Math.Clamp(ActualWidth*.265,310,405));
  panel.Children.Clear();inspector.ScrollToTop();if(b==null)return;
  var head=new DockPanel();Dock(head,Btn("关闭",Clear),System.Windows.Controls.Dock.Right);
  head.Children.Add(T(b.Boundary?"子图端口":doc.NodePath(b.Id)+"    节点详情",16,true));panel.Children.Add(head);
  if(b.Boundary){Note(panel,"此端口连接上一级画布。");return;}
  var n=b.Node;var prop=n["properties"]!.AsObject();var child=doc.Sub(n.S("type"));
  if(child!=null){var enter=Btn("进入子图    →",()=>surface.Enter(b.Id),true);enter.Margin=new(0,12,0,0);panel.Children.Add(enter);}
  Field(panel,"步骤名称",n.S("title"),v=>{n["title"]=v;if(child!=null)child["name"]=v;},false);
  Field(panel,"步骤要求",prop.S("scInstruction"),v=>prop["scInstruction"]=v);
  var named=n["widgets_values_named"] as JsonObject;var keys=named?.Select(x=>x.Key).ToList()??new();
  var vals=n.A("widgets_values");
  for(int i=0;i<vals.Count;i++){
   int idx=i;var label=i<keys.Count?keys[i]:"备注";
   Field(panel,label,vals[idx]?.ToString()??"",v=>{JsonNode? value=JsonValue.Create(v);if(double.TryParse(v,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var number)&&double.IsFinite(number)&&vals[idx]?.GetValueKind()==System.Text.Json.JsonValueKind.Number)value=JsonValue.Create(number);vals[idx]=value;if(named!=null)named[label]=value?.DeepClone();});
  }
  if(child==null){
   var done=new CheckBox{Content="本步骤已核对",IsChecked=prop.S("done")=="true",Margin=new(0,14,0,8)};
   done.Click+=(_,_)=>{doc.Snapshot();prop["done"]=done.IsChecked==true;surface.InvalidateVisual();Dirty();};panel.Children.Add(done);
  }
  var copy=Btn("复制本步要求与参数",()=>{Clipboard.SetText(n.S("title")+"\n"+prop.S("scInstruction")+"\n"+string.Join("\n",keys.Select(k=>k+"   "+named.S(k))));Info("已复制本步说明");});copy.Margin=new(0,9,0,6);panel.Children.Add(copy);
  var ev=Meta["evidence"]!.AsObject();string p=doc.NodePath(b.Id);var links=ev.A(p);
  Section(panel,"步骤资料    "+links.Count);panel.Children.Add(Btn("＋ 关联文件",()=>AddFile("node")));
  foreach(var x in links.ToList()){
   var file=x!.ToString();var row=new DockPanel{Margin=new(0,7,0,0)};Dock(row,Btn("×",()=>{doc.Snapshot();links.Remove(x);Dirty();Inspect();}),System.Windows.Controls.Dock.Right);
   var view=Picture(file)?Card(Path.GetFileName(file),file,196,94):Btn(Path.GetFileName(file),()=>ViewFile(file));view.ToolTip=file;row.Children.Add(view);panel.Children.Add(row);
  }
 }
}