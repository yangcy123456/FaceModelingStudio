using System.Globalization;

namespace CharacterStudio;
sealed class View
{
    public double Zoom=1; public Vector Pan; public bool Fitted;
    public readonly HashSet<int> Selected=new();
}
sealed class Draft
{
    public string Asset,Name; public int Revision; public bool Dirty;
    public JsonObject Graph; public List<string> Trail=new();
    public List<int> Wrappers=new();
    public Dictionary<string,View> Views=new();
    readonly List<string> past=new(), future=new();
    public Draft(JsonNode data){Asset=data.S("asset");Name=data.S("draft");Revision=(int)data["revision"]!.Num();Graph=data["graph"]!.AsObject();}
    public string Key=>string.Join(":",Wrappers);
    public string NodePath(int id)=>Key.Length==0?id.ToString():Key+":"+id;
    public View CurrentView=>Views.TryGetValue(Key,out var v)?v:Views[Key]=new();
    public JsonObject? Sub(string id)=>Graph["definitions"]?.Objects("subgraphs").FirstOrDefault(s=>s.S("id")==id);
    public JsonObject Layer=>Trail.Count==0?Graph:Sub(Trail[^1])!;
    public void Replace(JsonObject graph){
        Graph=graph;JsonObject layer=graph;int keep=0;
        for(;keep<Wrappers.Count;keep++){
            var match=layer.Objects("nodes").FirstOrDefault(n=>(int)n["id"].Num()==Wrappers[keep]&&n.S("type")==Trail[keep]);
            if(match==null||Sub(Trail[keep]) is not {} child)break;layer=child;
        }
        if(keep<Trail.Count){Trail.RemoveRange(keep,Trail.Count-keep);Wrappers.RemoveRange(keep,Wrappers.Count-keep);}
        past.Clear();future.Clear();
    }
    public void Snapshot(){past.Add(Graph.ToJsonString());if(past.Count>24)past.RemoveAt(0);future.Clear();Dirty=true;}
    public bool Undo(bool redo){
        var (from,to)=redo?(future,past):(past,future);
        if(from.Count==0)return false;
        to.Add(Graph.ToJsonString());Graph=JsonNode.Parse(from[^1])!.AsObject();from.RemoveAt(from.Count-1);
        while(Trail.Count>0 && Sub(Trail[^1])==null){Trail.RemoveAt(Trail.Count-1);Wrappers.RemoveAt(Wrappers.Count-1);}
        Dirty=true;return true;
    }
}
sealed class Box
{
    public JsonObject Node;public int Id;public Rect Rect;
    public JsonArray Ins,Outs; public bool Boundary=>Id<0;
    public Box(JsonObject n,int id,Rect r,JsonArray ins,JsonArray outs){Node=n;Id=id;Rect=r;Ins=ins;Outs=outs;}
    public Point Port(bool output,int i)=>new(output?Rect.Right:Rect.Left,Rect.Top+51+i*22);
}
record Wire(int Id,int From,int Out,int To,int In);
sealed class GraphSurface:FrameworkElement
{
    static SolidColorBrush Brush(string s){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(s)!;b.Freeze();return b;}
    static readonly Brush bg=Brush("#101C23"),card=Brush("#253741"),head=Brush("#304853"),accent=Brush("#7AE6C4"),ink=Brush("#F1F5F2"),muted=Brush("#C2D2D2"),group=Brush("#182A33");
    static readonly Pen edge=new(Brush("#597079"),1), wirePen=new(Brush("#75BFAF"),2.5), selectPen=new(accent,2.6);
    static readonly Typeface normal=new("Microsoft YaHei UI");
    readonly Dictionary<(string,double,double,bool),FormattedText> texts=new();
    public Draft? Doc; public Action? OnSelect,OnChange; public Action<string>? Notice;
    readonly List<Box> boxes=new(); readonly Dictionary<int,Box> byId=new();readonly List<Wire> wires=new();
    readonly List<(Rect Rect,string Label)> groups=new();
    public readonly Dictionary<string,string> Status=new();
    Point start,last,hover; string mode=""; Box? portBox;int portSlot;bool outputStart,moved,additive;
    Dictionary<int,Rect> origins=new(); HashSet<int> initialSelection=new();
    public GraphSurface(){Focusable=true;ClipToBounds=true;Cursor=Cursors.Arrow;SizeChanged+=(_,_)=>{if(Doc!=null&&!Doc.CurrentView.Fitted)Fit();};}
    public void Attach(Draft? doc){Doc=doc;mode="";Reload();if(doc!=null&&!doc.CurrentView.Fitted)Fit();InvalidateVisual();}
    public void Reload(){
        boxes.Clear();byId.Clear();wires.Clear();groups.Clear();texts.Clear();
        if(Doc==null)return;
        var layer=Doc.Layer;
        foreach(var n in layer.Objects("nodes")){
            var pos=n.A("pos");var size=n.A("size");var ins=n.A("inputs");var outs=n.A("outputs");
            if(pos.Count<2)continue;
            Add(new(n,(int)n["id"].Num(),new(pos[0].Num(),pos[1].Num(),Math.Max(150,size.ElementAtOrDefault(0).Num(240)),Math.Max(76+22*Math.Max(ins.Count,outs.Count),size.ElementAtOrDefault(1).Num(90))),ins,outs));
        }
        foreach(var (key,id) in new[]{("inputNode",-10),("outputNode",-20)}){
            if(layer[key] is not JsonObject n || n["bounding"] is not JsonArray b || b.Count<4)continue;
            var slots=layer.A(id==-10?"inputs":"outputs");
            if(slots.Count>0)Add(new(n,id,new(b[0].Num(),b[1].Num(),Math.Max(150,b[2].Num()),60+22*slots.Count),id==-20?slots:new(),id==-10?slots:new()));
        }
        foreach(var w in layer.A("links").Where(w=>w!=null))wires.Add(Parse(w!));
        foreach(var g in layer.Objects("groups"))if(g["bounding"] is JsonArray a && a.Count==4)groups.Add((new(a[0].Num(),a[1].Num(),Math.Max(0,a[2].Num()),Math.Max(0,a[3].Num())),g.S("title")));
        Doc.CurrentView.Selected.RemoveWhere(id=>!byId.ContainsKey(id));InvalidateVisual();
    }
    void Add(Box b){boxes.Add(b);byId[b.Id]=b;}
    static Wire Parse(JsonNode w)=>w is JsonArray a?new((int)a[0].Num(),(int)a[1].Num(),(int)a[2].Num(),(int)a[3].Num(),(int)a[4].Num()):
       new((int)w["id"].Num(),(int)w["origin_id"].Num(),(int)w["origin_slot"].Num(),(int)w["target_id"].Num(),(int)w["target_slot"].Num());
    public Box? Selected=>Doc==null?null:boxes.LastOrDefault(b=>Doc.CurrentView.Selected.Contains(b.Id));
    public void Fit(){
        if(Doc==null || boxes.Count==0 || ActualWidth<80 || ActualHeight<60)return;
        var r=boxes.Select(b=>b.Rect).Aggregate(Rect.Union);var v=Doc.CurrentView;
        v.Zoom=Math.Clamp(Math.Min((ActualWidth-64)/Math.Max(1,r.Width),(ActualHeight-80)/Math.Max(1,r.Height)),.06,1.25);
        v.Pan=new((ActualWidth-r.Width*v.Zoom)/2-r.X*v.Zoom,(ActualHeight-r.Height*v.Zoom)/2-r.Y*v.Zoom);v.Fitted=true;InvalidateVisual();
    }
    public Point World(Point p){var v=Doc!.CurrentView;return new((p.X-v.Pan.X)/v.Zoom,(p.Y-v.Pan.Y)/v.Zoom);}
    public void Zoom(Point anchor,double factor){
        if(Doc==null)return;var w=World(anchor);var v=Doc.CurrentView;v.Zoom=Math.Clamp(v.Zoom*factor,.045,3);v.Pan=new(anchor.X-w.X*v.Zoom,anchor.Y-w.Y*v.Zoom);InvalidateVisual();
    }
    void Label(DrawingContext d,string text,Point at,double width,double size,bool dim=false){
        if(width<8 || string.IsNullOrEmpty(text))return;
        text=text.Replace('\n',' ').Replace('\r',' ');if(text.Length>130)text=text[..130];
        var key=(text,width,size,dim);
        if(!texts.TryGetValue(key,out var f))texts[key]=f=new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,normal,size,dim?muted:ink,VisualTreeHelper.GetDpi(this).PixelsPerDip){MaxTextWidth=width,MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis};
        d.DrawText(f,at);
    }
    static void Curve(DrawingContext d,Point a,Point b,Pen pen){
        var geom=new StreamGeometry();double bend=Math.Clamp(Math.Abs(b.X-a.X)*.48,55,320);
        using(var c=geom.Open()){c.BeginFigure(a,false,false);c.BezierTo(new(a.X+bend,a.Y),new(b.X-bend,b.Y),b,true,false);}
        d.DrawGeometry(null,pen,geom);
    }
    int CountSteps(JsonObject layer)=>layer.Objects("nodes").Sum(n=>Doc?.Sub(n.S("type")) is {} sub?CountSteps(sub):1);
    protected override void OnRender(DrawingContext d){
        d.DrawRectangle(bg,null,new Rect(RenderSize));if(Doc==null)return;var v=Doc.CurrentView;
        var dot=Brush("#283943");
        double grid=26;
        for(double x=v.Pan.X%grid;x<ActualWidth;x+=grid)for(double y=v.Pan.Y%grid;y<ActualHeight;y+=grid)d.DrawEllipse(dot,null,new(x,y),.85,.85);
        d.PushTransform(new MatrixTransform(v.Zoom,0,0,v.Zoom,v.Pan.X,v.Pan.Y));
        var visible=new Rect(World(new()),World(new(ActualWidth,ActualHeight)));
        foreach(var g in groups.Where(g=>visible.IntersectsWith(g.Rect))){d.DrawRoundedRectangle(group,edge,g.Rect,14,14);Label(d,g.Label,g.Rect.TopLeft+new Vector(10,4),g.Rect.Width-20,17,true);}
        foreach(var w in wires)if(byId.TryGetValue(w.From,out var from)&&byId.TryGetValue(w.To,out var to))Curve(d,from.Port(true,w.Out),to.Port(false,w.In),wirePen);
        foreach(var b in boxes.Where(b=>visible.IntersectsWith(b.Rect))){
            var r=b.Rect;var selected=v.Selected.Contains(b.Id);
            d.DrawRoundedRectangle(card,selected?selectPen:edge,r,9,9);
            var shade=b.Boundary?head:b.Id switch{10 or 11=>Brush("#665032"),1 or 2 or 3 or 4=>Brush("#304E69"),5 or 6 or 7=>Brush("#236053"),8 or 9=>Brush("#584767"),_=>head};
            d.DrawRoundedRectangle(shade,null,new(r.X+1,r.Y+1,r.Width-2,34),7,7);
            string title=b.Boundary?(b.Id==-10?"子图输入":"子图输出"):b.Node.S("title",b.Node.S("type"));
            Label(d,title,new(r.X+12,r.Y+5),r.Width-24,17);
            for(int side=0;side<2;side++){
                var slots=side==1?b.Outs:b.Ins;
                for(int i=0;i<slots.Count;i++){var p=b.Port(side==1,i);d.DrawEllipse(accent,null,p,5.5,5.5);
                    Label(d,slots[i].S("name"),new(side==1?r.X+r.Width*.56:r.X+10,p.Y-9),r.Width*.43-10,13,true);}
            }
            if(!b.Boundary){
                var status=b.Node["properties"].S("done")=="true"?"✓  已核对":Status.GetValueOrDefault(Doc.NodePath(b.Id));
                string summary=status??(Doc.Sub(b.Node.S("type")) is {} child?CountSteps(child)+" 步   ·   双击展开":b.Node["properties"].S("scInstruction","单击编辑"));
                Label(d,summary,new(r.X+10,r.Bottom-24),r.Width-20,13,true);
            }
        }
        if(mode=="wire"&&portBox!=null){var p=portBox.Port(outputStart,portSlot);Curve(d,outputStart?p:hover,outputStart?hover:p,selectPen);}
        if(mode=="marquee"&&moved)d.DrawRectangle(null,selectPen,new Rect(World(start),hover));
        d.Pop();
    }
    (Box? Box,bool Out,int Slot) HitPort(Point p){
        double limit=Math.Clamp(8/Doc!.CurrentView.Zoom,6,15);
        foreach(var b in boxes.AsEnumerable().Reverse())for(int side=0;side<2;side++)
            for(int i=0;i<(side==1?b.Outs:b.Ins).Count;i++)if((b.Port(side==1,i)-p).Length<=limit)return(b,side==1,i);
        return(null,false,0);
    }
    protected override void OnMouseWheel(MouseWheelEventArgs e){Zoom(e.GetPosition(this),Math.Pow(1.16,e.Delta/120.0));e.Handled=true;}
    protected override void OnMouseDown(MouseButtonEventArgs e){
        Press(e.GetPosition(this),e.ChangedButton,e.ClickCount,Keyboard.Modifiers.HasFlag(ModifierKeys.Control),Keyboard.IsKeyDown(Key.Space));e.Handled=true;
    }
    internal void Press(Point screen,MouseButton button=MouseButton.Left,int count=1,bool control=false,bool space=false){
        if(Doc==null)return;Focus();start=last=screen;hover=World(start);moved=false;var v=Doc.CurrentView;
        var port=HitPort(hover);var hit=boxes.LastOrDefault(b=>b.Rect.Contains(hover));additive=control;
        if(button==MouseButton.Middle || space)mode="pan";
        else if(button==MouseButton.Right){
            if(port.Box!=null&&!port.Out){var w=wires.FirstOrDefault(w=>w.To==port.Box.Id&&w.In==port.Slot);if(w!=null){Doc.Snapshot();RemoveLink(w);Changed();}}
            else {var menu=new ContextMenu();var item=new MenuItem{Header="在此添加流程步骤"};var pt=hover;item.Click+=(_,_)=>AddStep(pt);menu.Items.Add(item);menu.IsOpen=true;}
            return;
        } else if(port.Box!=null){mode="wire";(portBox,outputStart,portSlot)=port;}
        else if(hit!=null){
            if(count==2 && Enter(hit.Id))return;
            if(!v.Selected.Contains(hit.Id)&&!additive)v.Selected.Clear();
            if(additive && v.Selected.Contains(hit.Id))v.Selected.Remove(hit.Id);else v.Selected.Add(hit.Id);
            origins=boxes.Where(b=>v.Selected.Contains(b.Id)&&!b.Boundary).ToDictionary(b=>b.Id,b=>b.Rect);
            mode="drag";OnSelect?.Invoke();
        }else{mode="marquee";initialSelection=additive?new(v.Selected):new();if(!additive)v.Selected.Clear();OnSelect?.Invoke();}
        CaptureMouse();InvalidateVisual();
    }
    protected override void OnMouseMove(MouseEventArgs e)=>MovePointer(e.GetPosition(this));
    internal void MovePointer(Point screen){
        if(Doc==null||mode=="")return;hover=World(screen);var delta=screen-start;var v=Doc.CurrentView;
        if(!moved&&delta.Length>2){moved=true;if(mode=="drag"&&origins.Count>0)Doc.Snapshot();}
        if(mode=="pan")v.Pan+=screen-last;
        if(mode=="drag"&&moved)foreach(var (id,r) in origins){
            var b=byId[id];var p=r.TopLeft+delta/v.Zoom;b.Rect=new Rect(p,r.Size);b.Node["pos"]=new JsonArray(p.X,p.Y);
        }
        if(mode=="marquee"&&moved){var rect=new Rect(World(start),hover);v.Selected.Clear();v.Selected.UnionWith(initialSelection);v.Selected.UnionWith(boxes.Where(b=>rect.IntersectsWith(b.Rect)).Select(b=>b.Id));}
        last=screen;InvalidateVisual();
    }
    protected override void OnMouseUp(MouseButtonEventArgs e)=>Release(e.GetPosition(this));
    internal void Release(Point screen){
        if(Doc==null||mode=="")return;
        if(mode=="wire"&&portBox!=null){var target=HitPort(World(screen));
            if(target.Box!=null&&target.Out!=outputStart){
                if(outputStart)Connect(portBox.Id,portSlot,target.Box.Id,target.Slot);else Connect(target.Box.Id,target.Slot,portBox.Id,portSlot);
            }}
        if(mode=="drag"&&moved)OnChange?.Invoke();
        if(mode=="marquee")OnSelect?.Invoke();mode="";ReleaseMouseCapture();InvalidateVisual();
    }
    public bool Enter(int id){
        if(Doc==null||!byId.TryGetValue(id,out var b)||Doc.Sub(b.Node.S("type"))==null)return false;
        Doc.Trail.Add(b.Node.S("type"));Doc.Wrappers.Add(id);bool first=!Doc.CurrentView.Fitted;Attach(Doc);
        if(first && Doc.CurrentView.Zoom<.53 && boxes.FirstOrDefault(n=>!n.Boundary) is {} focus)FocusNode(focus.Id,false);
        OnSelect?.Invoke();return true;
    }
    public void Back(){if(Doc==null||Doc.Trail.Count==0)return;Doc.Trail.RemoveAt(Doc.Trail.Count-1);Doc.Wrappers.RemoveAt(Doc.Wrappers.Count-1);Attach(Doc);OnSelect?.Invoke();}
    public void FocusNode(int id,bool select=true){
        if(Doc==null||!byId.TryGetValue(id,out var box))return;
        var v=Doc.CurrentView;v.Zoom=Math.Clamp(Math.Min(ActualWidth*.58/box.Rect.Width,ActualHeight*.75/box.Rect.Height),.4,1.1);
        v.Pan=new(ActualWidth*.42-(box.Rect.X+box.Rect.Width*.5)*v.Zoom,ActualHeight*.5-(box.Rect.Y+box.Rect.Height*.5)*v.Zoom);
        v.Fitted=true;if(select){v.Selected.Clear();v.Selected.Add(id);OnSelect?.Invoke();}InvalidateVisual();
    }
    void Changed(){Reload();OnChange?.Invoke();OnSelect?.Invoke();}
    void RemoveLink(Wire w){
        var links=Doc!.Layer.A("links");links.Remove(links.First(n=>Parse(n!).Id==w.Id));
        if(byId.TryGetValue(w.From,out var f))RemoveRef(f.Outs[w.Out],f.Boundary?"linkIds":"links",w.Id);
        if(byId.TryGetValue(w.To,out var t)){if(t.Boundary)RemoveRef(t.Ins[w.In],"linkIds",w.Id);else t.Ins[w.In]!["link"]=null;}
    }
    static void RemoveRef(JsonNode? port,string key,int id){if(port?[key] is JsonArray a)foreach(var item in a.Where(j=>j.Num()==id).ToList())a.Remove(item);}
    static void Append(JsonNode port,string key,int id){if(port[key] is not JsonArray)port[key]=new JsonArray();port.A(key).Add(id);}
    public bool Connect(int source,int slot,int target,int inlet){
        if(Doc==null||source==target||!byId.TryGetValue(source,out var s)||!byId.TryGetValue(target,out var t))return false;
        var a=s.Outs[slot]!;var b=t.Ins[inlet]!;var kind=a.S("type","*");
        if(kind!="*"&&b.S("type","*")!="*"&&kind!=b.S("type")){Notice?.Invoke("端口类型不同");return false;}
        var seen=new HashSet<int>();var queue=new Queue<int>();queue.Enqueue(target);
        while(queue.TryDequeue(out int k)){if(k==source){Notice?.Invoke("这条线会形成循环");return false;}if(seen.Add(k))foreach(var w in wires.Where(w=>w.From==k))queue.Enqueue(w.To);}
        var old=wires.FirstOrDefault(w=>w.To==target&&w.In==inlet);
        if(old?.From==source&&old.Out==slot)return false;
        Doc.Snapshot();if(old!=null)RemoveLink(old);
        var l=Doc.Layer;var state=l["state"];int id=1+(int)Math.Max(wires.Select(w=>w.Id).DefaultIfEmpty().Max(),(state?["lastLinkId"]??l["last_link_id"]).Num());
        if(state!=null)state["lastLinkId"]=id;else l["last_link_id"]=id;
        JsonNode rec=Doc.Trail.Count==0 && !(l.A("links").FirstOrDefault() is JsonObject)?new JsonArray(id,source,slot,target,inlet,kind):
          new JsonObject{["id"]=id,["origin_id"]=source,["origin_slot"]=slot,["target_id"]=target,["target_slot"]=inlet,["type"]=kind};
        l.A("links").Add(rec);Append(a,s.Boundary?"linkIds":"links",id);if(t.Boundary)Append(b,"linkIds",id);else b["link"]=id;
        Changed();return true;
    }
    public void AddStep(Point p){
        if(Doc==null)return;Doc.Snapshot();var l=Doc.Layer;
        int id=1+(int)Math.Max(boxes.Select(b=>b.Id).DefaultIfEmpty().Max(),(l["state"]?["lastNodeId"]??l["last_node_id"]).Num());
        if(l["state"] is JsonObject state)state["lastNodeId"]=id;else l["last_node_id"]=id;
        var n=new JsonObject{["id"]=id,["type"]="SCDesktopStep",["title"]="新步骤",["pos"]=new JsonArray(p.X,p.Y),["size"]=new JsonArray(250,110),["properties"]=new JsonObject(),
          ["inputs"]=new JsonArray(new JsonObject{["name"]="输入",["type"]="*",["link"]=null}),["outputs"]=new JsonArray(new JsonObject{["name"]="结果",["type"]="*",["links"]=new JsonArray()}),["widgets_values"]=new JsonArray("")};
        l.A("nodes").Add(n);Doc.CurrentView.Selected.Clear();Doc.CurrentView.Selected.Add(id);Changed();
    }
    public void DeleteSelected(){if(Doc==null)return;var ids=Doc.CurrentView.Selected.Where(id=>id>=0).ToHashSet();if(ids.Count==0)return;Doc.Snapshot();
        foreach(var w in wires.Where(w=>ids.Contains(w.From)||ids.Contains(w.To)).ToList())RemoveLink(w);
        foreach(var id in ids)Doc.Layer.A("nodes").Remove(byId[id].Node);Doc.CurrentView.Selected.Clear();Changed();}
    public void Undo(bool redo){if(Doc?.Undo(redo)==true)Changed();}
    internal Point ScreenPoint(int id,bool? output=null,int slot=0){
        var b=byId[id];var w=output.HasValue?b.Port(output.Value,slot):b.Rect.TopLeft+new Vector(24,13);
        var v=Doc!.CurrentView;return new(w.X*v.Zoom+v.Pan.X,w.Y*v.Zoom+v.Pan.Y);
    }
}
