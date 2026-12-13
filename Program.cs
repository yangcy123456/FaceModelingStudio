global using System.IO;
global using System.Text.Json.Nodes;
global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using System.Windows.Input;
global using System.Windows.Media.Imaging;
using System.Text.Json;
using System.Reflection;
using System.Text.RegularExpressions;
namespace CharacterStudio;
static class J {
 public static string S(this JsonNode? n,string key,string fallback="")=>n?[key]?.ToString()??fallback;
 public static JsonArray A(this JsonNode? n,string key)=>n?[key] as JsonArray??new();
 public static IEnumerable<JsonObject> Objects(this JsonNode? n,string key)=>n.A(key).OfType<JsonObject>();
 public static double Num(this JsonNode? n,double fallback=0)=>double.TryParse(n?.ToString(),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var v)?v:fallback;
}
sealed class Library {
 public readonly string Folder,Root;
 public Library(string folder,string root){Folder=folder;Root=root;Directory.CreateDirectory(folder);}
 public IEnumerable<string> Ids()=>Directory.EnumerateDirectories(Folder).Select(d=>Path.GetFileName(d)).Where(id=>Regex.IsMatch(id,@"^L[0-9]{2,8}$")&&Latest(id)>0).OrderBy(id=>int.Parse(id[1..]));
 string Dir(string id)=>Regex.IsMatch(id,@"^L[0-9]{2,8}$")?Path.Combine(Folder,id):throw new InvalidDataException("编号错误");
 int Latest(string id)=>!Directory.Exists(Dir(id))?0:Directory.EnumerateFiles(Dir(id),"*.json").Select(f=>int.TryParse(Path.GetFileNameWithoutExtension(f),out var n)?n:0).DefaultIfEmpty(0).Max();
 public string PathFor(string id,int rev)=>Path.Combine(Dir(id),rev.ToString("D6")+".json");
 public Draft Open(string id,int rev=0){
  if(rev==0)rev=Latest(id);
  var d=new Draft(JsonNode.Parse(File.ReadAllText(PathFor(id,rev)))!);
  if(d.Asset!=id||d.Revision!=rev)throw new InvalidDataException("人物编号与修订不一致");return d;
 }
 public void Save(Draft doc){
  Directory.CreateDirectory(Dir(doc.Asset));
  if(doc.Revision!=Latest(doc.Asset))throw new IOException("已有更新的修订，请另存副本，避免覆盖。");
  int next=doc.Revision+1;string file=PathFor(doc.Asset,next),temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   var json=JsonSerializer.Serialize(new{asset=doc.Asset,draft=doc.Name,revision=next,graph=doc.Graph},new JsonSerializerOptions{WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping});
   File.WriteAllText(temp,json);File.Move(temp,file,false);
   doc.Revision=next;doc.Dirty=false;
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 public Draft Create(string name, Draft? clone=null){
  using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Pipeline.json")!;
  var g=clone==null?JsonNode.Parse(stream)!.AsObject():clone.Graph.DeepClone().AsObject();
  string id="L"+(Ids().Select(k=>int.Parse(k[1..])).DefaultIfEmpty(0).Max()+1).ToString("D2");
  var extra=g["extra"]!.AsObject();
  if(clone==null)extra["person"]=new JsonObject{["version"]="初稿",["note"]="",["models"]=new JsonArray(),["gallery"]=new JsonArray(),["evidence"]=new JsonObject()};
  extra["person"]!["name"]=name;g["id"]=Guid.NewGuid().ToString();
  var d=new Draft(new JsonObject{["asset"]=id,["draft"]=name,["graph"]=g,["revision"]=0});Save(d);return d;
 }
}
static class Program {
 [STAThread] public static int Main(string[] args){
  try{
   var app=new Application();app.ShutdownMode=ShutdownMode.OnMainWindowClose;
   string fallback=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"FaceModelingStudio");
   if(args.Length==2 && args[0]=="--tour")return Tour.Render(Path.GetFullPath(args[1]));
   var library=new Library(fallback,fallback);
   var id=library.Ids().FirstOrDefault()??library.Create("新人物").Asset;
   var win=new Studio(library,library.Open(id));
   if(args.Length==2&&args[0]=="--preview")return Tour.Preview(win,Path.GetFullPath(args[1]));
   app.DispatcherUnhandledException+=(_,e)=>{MessageBox.Show(win,e.Exception.Message,"人物工作台");e.Handled=true;};
   return app.Run(win);
  }catch(Exception e){if(args.Length==0)MessageBox.Show(e.Message,"人物工作台");else Console.Error.WriteLine(e);return 1;}
 }
}