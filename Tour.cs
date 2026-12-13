namespace CharacterStudio;
static class Tour {
 public static int Preview(Studio w,string dir){
  Directory.CreateDirectory(dir);
  foreach(var tag in new[]{"pipeline","person","skin"}){
   if(tag=="person")w.Page(true);
   if(tag=="skin"){w.Page(false);w.surface.Enter(5);w.surface.Enter(506);w.surface.FocusNode(50602);}
   var root=w.shell;root.Width=1600;root.Height=930;
   root.Measure(new Size(1600,930));root.Arrange(new Rect(0,0,1600,930));root.UpdateLayout();
   w.surface.Fit();root.UpdateLayout();
   var img=new RenderTargetBitmap(1600,930,96,96,PixelFormats.Pbgra32);img.Render(root);
   var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));using var f=File.Create(Path.Combine(dir,tag+".png"));enc.Save(f);
  }
  return 0;
 }
 public static int Render(string dir){
  Directory.CreateDirectory(dir);
  var scratch=Path.Combine(dir,"check-"+Guid.NewGuid().ToString("N"));
  var db=new Library(scratch,scratch);
  var d=db.Create("清禾");var w=new Studio(db,d);
  const int width=1600,height=900;
  void Draw(string name){
   var root=w.shell;root.Width=width;root.Height=height;
   root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
   w.surface.Fit();root.UpdateLayout();
   var img=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);img.Render(root);
   var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));using var f=File.Create(Path.Combine(dir,name+".png"));enc.Save(f);
  }
  void Go(params int[] ids){
   while(d.Trail.Count>0)w.surface.Back();
   foreach(int id in ids)if(!w.surface.Enter(id))throw new Exception("找不到阶段");
  }
  try{
   Draw("01");w.Page(true);Draw("02");w.Page(false);Go(10);Draw("03");
   w.surface.FocusNode(1001);Draw("04");
   var node=d.Layer.Objects("nodes").First(n=>n["id"].Num()==1001);d.Snapshot();
   node.A("widgets_values")[0]="清禾";node["widgets_values_named"]!["姓名"]="清禾";node["properties"]!["done"]=true;
   w.surface.FocusNode(1001);w.Save();Draw("05");
   if(db.Open("L01").Graph.ToJsonString()!=d.Graph.ToJsonString())throw new Exception("修订回读错误");
   Go(11);Draw("06");Go(1);Draw("07");Go(2);Draw("08");Go(3);Draw("09");Go(4);Draw("10");
   Go(5);Draw("11");Go(5,505);Draw("12");Go(5,506);w.surface.FocusNode(50602);Draw("13");
   Go(5,507);Draw("14");Go(5,508);Draw("15");Go(6);Draw("16");Go(7);Draw("17");Go(8);Draw("18");Go(9);Draw("19");
   Go();Draw("20");
   void SelectStep(string id,int step, params int[] route){Go(route);w.surface.FocusNode(step);Draw(id);}
   void Example(string filename,int step,params string[] examples){
    var item=d.Layer.Objects("nodes").First(n=>n["id"].Num()==step);
    var names=item["widgets_values_named"]!.AsObject().Select(e=>e.Key).ToArray();
    d.Snapshot();
    for(int j=0;j<examples.Length;j++){item.A("widgets_values")[j]=examples[j];item["widgets_values_named"]![names[j]]=examples[j];}
    w.surface.FocusNode(step);w.Save();Draw(filename);
   }
   SelectStep("21",1001,10);Example("22",1001,"清禾","26","沿海灯塔的值守员","安静，略带警觉","保留偏窄眼距和圆鼻尖");
   SelectStep("23",1101,11);SelectStep("24",103,1);SelectStep("25",201,2);
   SelectStep("26",303,3);Example("27",303,"新增不超过 50,000 个三角面","眼睑边、嘴角、肩颈","低模固定，高模只作参考");
   SelectStep("28",404,4);SelectStep("29",504,5);SelectStep("30",50503,5,505);
   Go(5,506);Draw("31");w.surface.FocusNode(50602);Draw("32");
   Example("33",50602,"","","0.337","","只调整鼻尖高光，保持面颊不变");
   SelectStep("34",606,6);SelectStep("35",705,7);SelectStep("36",804,8);
   SelectStep("37",902,9);Example("38",902,"保留下睑边缘，只修浅眼下斜沟。锁定 UV 与贴图，同机位复拍。");
   Go();Draw("39");
   int count=d.Graph.A("nodes").Count;
   w.surface.AddStep(new Point(20,570));if(d.Graph.A("nodes").Count!=count+1)throw new Exception("添加失败");
   if(!w.surface.Connect(9,0,12,0))throw new Exception("连线失败");w.surface.Undo(false);w.surface.Undo(false);
   if(d.Graph.A("nodes").Count!=count)throw new Exception("撤销失败");
   var next=db.Create("第二位");if(next.Asset!="L02"||next.Graph.ToJsonString().Contains("清禾"))throw new Exception("隔离失败");
   var copy=db.Create("另存的人物",d);if(copy.Asset!="L03")throw new Exception("副本失败");
   var old=db.Open("L01",1);bool conflict=false;try{db.Save(old);}catch(IOException){conflict=true;}if(!conflict)throw new Exception("未拦截并发冲突");
   File.WriteAllText(Path.Combine(dir,"checks.txt"),"PASS · offline graph / navigation / save / undo / isolated new draft / copy / stale-write guard");
   return 0;
  }catch(Exception ex){File.WriteAllText(Path.Combine(dir,"error.txt"),ex.ToString());return 1;}
 }
}