using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Xml;

partial class Fox {
 [DllImport("user32.dll")] static extern IntPtr GetDlgItem(IntPtr handle,int id);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int length);
 static void Render(Fox ui,string name){RenderWindow(ui.studio,name);}
 static void RenderWindow(Window host,string name){
  host.UpdateLayout();RenderView((FrameworkElement)host.Content,name);
 }
 static void RenderView(FrameworkElement visual,string name){
  var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)visual.ActualWidth,(int)visual.ActualHeight,96,96,PixelFormats.Pbgra32);
  bmp.Render(visual);
  var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
  png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
  using(var stream=File.Create("pipa-test-"+name+".png"))png.Save(stream);
 }
 static async Task TestSemantic(Fox ui,bool timing){
  var saved=json.Deserialize<Config>(LocalStore.ReadSettings(Path.Combine(LocalStore.storage,"PipaFox.dat")));
  ui.cfg=new Config{url=saved.url,key=saved.key,model=saved.model,route=saved.route,auth=saved.auth,provider=saved.provider};
  ui.history.Clear();
  ui.cfg.computer.engine=1;
  foreach(string k in new[]{"search","browse","summarize","wiki"})ui.cfg.computer.rules[k]=2;
  if(timing){
   Console.Error.WriteLine(ui.cfg.model);
   ui.LeaveStudio();
   await Task.Delay(4400);
   if(ui.full||ui.panelRoot!=null)throw new Exception("Painel ainda aberto");
   using(var proc=System.Diagnostics.Process.GetCurrentProcess())Console.Error.WriteLine("After close MiB "+proc.WorkingSet64/1048576.0);
   var opening=System.Diagnostics.Stopwatch.StartNew();
   ui.EnterStudio();
   Console.Error.WriteLine("Reopen ms "+opening.ElapsedMilliseconds);
   for(int pass=0;pass<2;pass++)foreach(string prompt in new[]{"Quem é o presidente do Banco Central do Brasil?","Quem ocupa a presidência da Câmara dos Deputados do Brasil?"}){
    ui.history.Clear();
    var clock=System.Diagnostics.Stopwatch.StartNew();
    string result=await ui.Reply(prompt);
    if(!result.Contains("https://")||!Recall.Fold(result).Contains(prompt.Contains("Central")?"galipolo":"motta"))throw new Exception("Confira a resposta e as fontes da pesquisa.");
    Console.Error.WriteLine(clock.ElapsedMilliseconds+"ms "+result.Substring(0,Math.Min(360,result.Length)));
   }
   return;
  }
  string path=Path.GetFullPath("voice-test.wav");
  if(!Recorder.PrepareSpeech(path))throw new Exception("Silence");
  string question=Recorder.LocalSpeech(path);
  Console.Error.WriteLine(question);
  if(!question.ToLowerInvariant().Contains("central"))throw new Exception("Voice");
  foreach(var q in new[]{question,"Quem ocupa a presidência da Câmara dos Deputados do Brasil?","Quanto é 15 mais 9?"}){
   string a=await ui.Reply(q);
   Console.Error.WriteLine(a.Substring(0,Math.Min(a.Length,550)));
   if(a.Contains("\n\nFontes\n")==q.StartsWith("Quanto")||q==question&&!Recall.Fold(a).Contains("galipolo")||q.StartsWith("Quem ocupa")&&!a.Contains("Motta"))throw new Exception("Decision");
  }
 }
 static async Task TestLive(Fox ui){
  ui.cfg.mode=2;ui.cfg.computer.rules["search"]=2;
  foreach(var q in new[]{"qual a temperatura em sjp ma","Vai chover amanhã em São Paulo SP?","Qual a cotação do dólar hoje?"}){
   string result=await ui.Reply(q);
   Console.Error.WriteLine(result);
   if(!result.Contains("https://")||q.Contains("sjp")&&!result.Contains("São João dos Patos"))throw new Exception("Live lookup failed");
  }
  ui.cfg.computer.rules["search"]=0;
  var hits=await Reader.LookupText("https://www.bing.com/search?q=noticias+brasil+hoje",null,System.Threading.CancellationToken.None);
  if(hits.Links.Count==0)throw new Exception("No links");
  Console.Error.WriteLine("Bing: "+hits.Links.Count);
  if(!(await ui.Reply("qual a temperatura em sjp ma")).Contains("bloqueada"))throw new Exception("Search policy");
 }
 static async Task TestRouting(Fox ui){
  var server=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);
  server.Start();
  try{
   ui.cfg=new Config{mode=0,model="principal",lightModel="leve",reserveModel="reserva",models=new List<string>{"principal","leve","reserva"},shareNotes=true};
   ui.cfg.notes.Add(new MemoryNote{topic="basalto",detail="incluida"});
   ui.cfg.notes.Add(new MemoryNote{topic="basalto",detail="excluida",project="Outro"});
   ui.cfg.url="http://127.0.0.1:"+((System.Net.IPEndPoint)server.LocalEndpoint).Port;
   var responder=Task.Run(()=>{
    for(int i=0;i<3;i++){
     using(var client=server.AcceptTcpClient())
     using(var stream=client.GetStream()){
      string head="";while(!head.EndsWith("\r\n\r\n")&&head.Length<8192)head+=(char)stream.ReadByte();
      int count=int.Parse(System.Text.RegularExpressions.Regex.Match(head,@"(?i)Content-Length:\s*(\d+)").Groups[1].Value);
      string data=Encoding.UTF8.GetString(new BinaryReader(stream).ReadBytes(count));
      var id=new[]{"leve","reserva","principal"}[i];
      if(!data.Contains("\"model\":\""+id+"\"")||data.Contains("excluida")||data.Contains("incluida")!=(i<2))throw new Exception("Model or notes");
      var payload=json.Serialize(new {choices=new[]{new {message=new {content="Teste de integração"}}},usage=new {total_tokens=25,cost_usd=0.001}});
      var bytes=Encoding.UTF8.GetBytes(payload);
      byte[] header=Encoding.ASCII.GetBytes("HTTP/1.1 "+(i==0?"503 Unavailable":"200 OK")+"\r\nConnection: close\r\nContent-Type: application/json\r\nContent-Length: "+bytes.Length+"\r\n\r\n");
      stream.Write(header,0,header.Length);stream.Write(bytes,0,bytes.Length);
     }
    }
   });
   if(await ui.Reply("O que é basalto?")!="Teste de integração")throw new Exception("Light");
   await ui.Reply("Compare dois tipos de árvores");
   await responder;
   if(ui.usage.Count!=2||ui.usage.Values.Sum(v=>v.tokens)!=50||ui.usage.Values.Sum(v=>v.usd)!=0.002m)throw new Exception("Meter");
   ui.Go("models");
   Console.Error.WriteLine("Routing + usage + context OK");
  }finally{server.Stop();}
 }
 static async Task TestReports(Fox ui){
  ui.cfg.mode=2;ui.cfg.computer.rules["browse"]=2;
  ui.Page("taskScroll");
  var normal=Research.Make("Baixa","https://example.org/",false);
  ui.cfg.reports.Add(normal);
  var high=Research.Make("Leitura","https://example.org/\nhttps://example.com/",true);
  ui.cfg.reports.Add(high);
  if(Research.Next(ui.cfg)!=high)throw new Exception("Priority");
  normal.state=Research.Paused;
  ui.PumpReports();
  ui.SetJob(high,Research.Paused);
  for(int i=0;i<100&&ui.reading!=null;i++)await Task.Delay(60);
  if(ui.reading!=null||high.state!=Research.Paused||high.parts.Count!=0)throw new Exception("Pause");
  var page=await LitePage.Fetch(high.urls[0],System.Threading.CancellationToken.None,true);
  high.Store(page.Text);high.state=Research.Pending;
  LocalStore.Persist(ui.cfg);
  ui.cfg=json.Deserialize<Config>(LocalStore.ReadSettings(LocalStore.file));
  high=ui.cfg.reports[1];
  ui.cfg.computer.rules["browse"]=0;ui.PumpReports();
  if(ui.reading!=null||high.parts.Count!=1)throw new Exception("Permission");
  ui.cfg.computer.rules["browse"]=2;ui.PumpReports();
  for(int i=0;i<250&&ui.reading!=null;i++)await Task.Delay(100);
  var result=json.Deserialize<Config>(LocalStore.ReadSettings(LocalStore.file)).reports[1];
  if(result.state!=Research.Finished||result.parts.Count!=2||result.parts[0]!=page.Text)throw new Exception("Resume "+result.state);
  var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"PipaReport-"+Guid.NewGuid().ToString("N")));
  string output=Path.Combine(dir.FullName,"teste.txt");
  try{
   WorkspaceFiles.Run(dir.FullName,"create","teste.txt|"+result.Report());
   if(File.ReadAllText(output)!=result.Report().Trim())throw new Exception("Output");
   ui.cfg.computer.folder=dir.FullName;
   ui.cfg.computer.rules["read"]=0;
   var local=Research.Make("Notas","teste.txt",false,dir.FullName);
   if(local.Allowed(ui.cfg))throw new Exception("Blocked read");
   ui.cfg.computer.rules["read"]=2;ui.cfg.computer.rules["browse"]=0;
   if(!local.Allowed(ui.cfg))throw new Exception("Separate policy");
   ui.cfg.computer.folder="";if(local.Allowed(ui.cfg))throw new Exception("Wrong project");
   try{Research.Make("Escape","..\\teste.txt",false,dir.FullName);throw new Exception("Escape");}catch(ArgumentException){}
   ui.cfg.computer.folder=dir.FullName;
   ui.Desk<CheckBox>("projectReport").IsChecked=true;
   ui.Desk<TextBox>("reportName").Text="Notas";
   ui.Desk<TextBox>("reportUrls").Text="teste.txt";
   ui.D("enqueue").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   for(int i=0;i<100&&ui.reading!=null;i++)await Task.Delay(50);
   var saved=json.Deserialize<Config>(LocalStore.ReadSettings(LocalStore.file));
   if(saved.reports.Count!=3||saved.reports[2].state!=Research.Finished||!saved.reports[2].parts.Single().Contains("example.org"))throw new Exception("Local report");
   if(saved.activity.Any(x=>x.Contains("teste.txt")||x.Contains("example.org")))throw new Exception("Private log");
   ui.cfg.reports.RemoveAt(2);ui.Desk<CheckBox>("projectReport").IsChecked=false;
   ui.cfg.computer.rules["browse"]=2;
   try{WorkspaceFiles.Run(dir.FullName,"create","teste.txt|outro");throw new Exception("Overwrite");}catch(IOException){}
  }finally{File.Delete(output);dir.Delete();}
  ui.SetJob(ui.cfg.reports[0],Research.Cancelled);
  if(ui.cfg.reports[0].state!=Research.Cancelled)throw new Exception("Cancel");
  ui.Desk<TextBox>("reportName").Text="Entrada";
  ui.Desk<TextBox>("reportUrls").Text="https://example.org/";
  ui.D("enqueue").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(ui.cfg.reports.Count!=3)throw new Exception("Queue");
  for(int i=0;i<250&&ui.reading!=null;i++)await Task.Delay(100);
  if(ui.cfg.reports[2].state!=Research.Finished)throw new Exception("Submit");
  Console.Error.WriteLine("Reports OK");
 }
 static void TestPlanner(){
  var token=System.Threading.CancellationToken.None;
  var gate=new StepGate();gate.Toggle();
  var pending=Task.Run(()=>gate.Wait(token));
  if(pending.Wait(100))throw new Exception("Pause");
  gate.Toggle();if(!pending.Wait(2000))throw new Exception("Resume");
  using(var cancel=new System.Threading.CancellationTokenSource()){
   gate.Toggle();
   var stopped=Task.Run(()=>gate.Wait(cancel.Token));cancel.Cancel();
   try{stopped.GetAwaiter().GetResult();throw new Exception("Cancel");}catch(OperationCanceledException){}
  }
  var log=new List<string>();
  Func<Decision,int,Task<string>> act=(d,i)=>{log.Add(d.Action);return Task.FromResult("ok");};
  Func<int,string,Task<string>> think=(i,t)=>Task.FromResult(json.Serialize(new {action=i==1?"mouse":i==3?"keyboard":"finish",arg="Teste"}));
  if(Planner.Run(think,act,token,true).GetAwaiter().GetResult()!="Teste"||string.Join(",",log)!="mouse,screen,keyboard,screen")throw new Exception("verify");
  log.Clear();
  Planner.Run((i,t)=>Task.FromResult("{\"action\":\"screen\",\"arg\":\"\"}"),act,token).GetAwaiter().GetResult();
  if(log.Count!=12)throw new Exception("limit");
  log.Clear();
  Planner.Run((i,t)=>Task.FromResult("{\"action\":\"keyboard\",\"arg\":\"olá\"}"),act,token).GetAwaiter().GetResult();
  if(log.Count!=1)throw new Exception("repeat");
  try{Decision.Parse("{\"action\":\"unknown\",\"arg\":\"abc\"}");throw new Exception("unknown");}catch(ArgumentException){}
  using(var stop=new System.Threading.CancellationTokenSource()){
   stop.Cancel();
   try{Planner.Run(think,act,stop.Token).GetAwaiter().GetResult();throw new Exception("cancel");}catch(OperationCanceledException){}
  }
  var blocked=Planner.Run(think,(d,i)=>Task.FromResult("Ação bloqueada"),token).GetAwaiter().GetResult();
  if(blocked!="Ação bloqueada")throw new Exception("blocked");
 }
 static async Task TestGoal(Fox ui){
  var server=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);
  server.Start();
  ui.cfg.url="http://127.0.0.1:"+((System.Net.IPEndPoint)server.LocalEndpoint).Port;
  ui.cfg.computer.autonomous=true;
  foreach(string id in new[]{"screen","keyboard","mouse"})ui.cfg.computer.rules[id]=2;
  var form=new Window{Width=480,Height=230,Title="Pipa • Simulação",WindowStartupLocation=WindowStartupLocation.CenterScreen};
  var layout=new StackPanel{Margin=new Thickness(22)};form.Content=layout;
  var input=new TextBox{Height=48};layout.Children.Add(input);
  var button=new Button{Content="Validar teste",Height=52};layout.Children.Add(button);
  bool clicked=false;button.Click+=delegate{clicked=input.Text=="Olá Pipa";};
  try{
   form.Show();input.Focus();
   ui.target=new WindowAction{Handle=new System.Windows.Interop.WindowInteropHelper(form).Handle,ProcessId=System.Diagnostics.Process.GetCurrentProcess().Id,Name="Teste"};
   var responder=Task.Run(()=>{
    for(int i=0;i<4;i++){
     using(var client=server.AcceptTcpClient())
     using(var stream=client.GetStream()){
      string head="";while(!head.EndsWith("\r\n\r\n")&&head.Length<8192)head+=(char)stream.ReadByte();
      int count=int.Parse(System.Text.RegularExpressions.Regex.Match(head,@"(?i)Content-Length:\s*(\d+)").Groups[1].Value);
      string data=Encoding.UTF8.GetString(new BinaryReader(stream).ReadBytes(count));
      if((i>0)!=data.Contains("image/jpeg"))throw new Exception("frame "+i);
      var next=new {action=new[]{"screen","keyboard","mouse","finish"}[i],arg=new[]{"","Olá Pipa","Validar teste","Concluído"}[i]};
      string content=json.Serialize(next);
      var bytes=Encoding.UTF8.GetBytes(json.Serialize(new {choices=new[]{new {message=new {content}}}}));
      byte[] header=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Type: application/json\r\nContent-Length: "+bytes.Length+"\r\n\r\n");
      stream.Write(header,0,header.Length);stream.Write(bytes,0,bytes.Length);
     }
    }
   });
   string result=await ui.Reply("Queria que o campo ficasse com a saudação “Olá Pipa” e depois fosse validado.");
   Console.Error.WriteLine(result+" / clicked "+clicked+" / steps "+ui.cfg.activity.Count);
   if(!clicked||result!="Concluído"||ui.cfg.activity.Count!=5)throw new Exception("goal");
   await responder;
  }finally{server.Stop();form.Close();}
 }
 static long PrivateMB(int[] ids){
  long bytes=0;
  foreach(int id in ids)try{using(var proc=System.Diagnostics.Process.GetProcessById(id))bytes+=proc.PrivateMemorySize64;}catch(ArgumentException){}
  return bytes/1048576;
 }
 static void TestComputer(){
  TestPlanner();
  var lite=LitePage.Parse(new Uri("https://example.org/"),"<body><p>Olá mundo</p><script>esc</script><a href='/test'>Teste</a><a href='file:///'>file</a></body>");
  if(lite.Text.Contains("esc")||lite.Links.Single()!="https://example.org/test")throw new Exception("lite");
  var c=new Config();
  string folder=Path.Combine(Environment.CurrentDirectory,"pipa-test-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(folder);
  c.computer.folder=folder;
  Func<string,bool> reject=details=>false;
  Func<string,bool> fail=details=>{throw new Exception("unexpected approval");};
  string arg;
  if(DesktopTools.Resolve("Pipa, você pode clicar no botão Salvar?",out arg).Id!="mouse"||arg!="Salvar")throw new Exception("mouse");
  if(DesktopTools.Resolve("Pipa, por favor, pesquise e resuma energia solar.",out arg).Id!="browse"||arg!="energia solar")throw new Exception("browse");
  if(DesktopTools.Resolve("O que aparece na minha tela?",out arg).Id!="screen")throw new Exception("screen");
  if(DesktopTools.Resolve("Digite Olá, Maria",out arg).Id!="keyboard"||arg!="Olá, Maria")throw new Exception("typing");
  if(Reader.PublicPage("file:///C:/")||Reader.PublicPage("https://localhost")||!Reader.PublicPage("https://example.org"))throw new Exception("url");
  var view=DesktopTools.Resolve("Veja minha tela",out arg);c.computer.rules["screen"]=0;
  DesktopTools.Dispatch(c,view,arg,fail,()=>{throw new Exception("blocked");}).GetAwaiter().GetResult();
  if(DesktopTools.Resolve("Pipa, abra a calculadora",out arg).Id!="open"||arg!="calculadora")throw new Exception("open");
  if(DesktopTools.Resolve("Pesquise sobre energia solar",out arg).Id!="search"||arg!="energia solar")throw new Exception("search");
  if(!DesktopTools.SearchUrl(c.computer,"um & dois").Contains("%26"))throw new Exception("query");
  var tool=DesktopTools.Resolve("/criar notas.txt | Olá",out arg);
  if(DesktopTools.Resolve("Pipa, me diz o que você está vendo na minha tela?",out arg).Id!="screen")throw new Exception("natural vision");
  if(DesktopTools.Resolve("Procure na internet por energia solar e me faça um resumo",out arg).Id!="browse"||arg!="energia solar")throw new Exception("natural search");
  foreach(var id in new[]{"mouse","keyboard","browse","summarize"}){
   c.computer.rules[id]=0;
   var blocked=DesktopTools.Dispatch(c,DesktopTools.All.Find(t=>t.Id==id),"teste",fail,()=>{throw new Exception("unauthorized");}).GetAwaiter().GetResult();
   if(!blocked.StartsWith("Ação bloqueada"))throw new Exception("policy "+id);
  }
  string path=Path.Combine(folder,"notas.txt");
  try{
   var launcher=DesktopTools.Resolve("Abra teste",out arg);
   c.computer.programs["teste"]=typeof(Fox).Assembly.Location;
   DesktopTools.Dispatch(c,launcher,arg,details=>true).GetAwaiter().GetResult();

   DesktopTools.Resolve("/criar notas.txt | Olá",out arg);
   DesktopTools.Dispatch(c,tool,arg,reject).GetAwaiter().GetResult();
   if(File.Exists(path))throw new Exception("reject");
   c.computer.rules["create"]=0;
   DesktopTools.Dispatch(c,tool,arg,fail).GetAwaiter().GetResult();
   if(File.Exists(path))throw new Exception("deny");
   c.computer.rules["create"]=2;c.mode=1;
   DesktopTools.Dispatch(c,tool,arg,fail).GetAwaiter().GetResult();
   if(File.Exists(path))throw new Exception("plan");
   c.mode=2;DesktopTools.Dispatch(c,tool,arg,fail).GetAwaiter().GetResult();
   if(File.ReadAllText(path)!="Olá")throw new Exception("create");
   try{WorkspaceFiles.Run(folder,"create","notas.txt | outro");throw new Exception("overwrite");}catch(IOException){}
   WorkspaceFiles.Run(folder,"append","notas.txt | segunda linha");
   if(!WorkspaceFiles.Run(folder,"read","notas.txt").Contains("segunda linha"))throw new Exception("append");
   WorkspaceFiles.Run(folder,"mkdir","estudos");
   WorkspaceFiles.Run(folder,"copy","notas.txt | estudos/copia.txt");
   WorkspaceFiles.Run(folder,"move","estudos/copia.txt | nova.txt");
   if(!WorkspaceFiles.Run(folder,"list","").Contains("nova.txt"))throw new Exception("list");
   foreach(var invalid in new[]{@"..\fora.txt",@"C:\fora.txt","comando.exe","arquivo.txt:outro","NUL.txt"}){
    try{WorkspaceFiles.Run(folder,"read",invalid);throw new Exception("path");}catch(ArgumentException){}
   }
   File.WriteAllLines(LocalStore.LogFile,Enumerable.Range(0,101).Select(i=>i.ToString()).ToArray(),Encoding.ASCII);
   long cursor=-1;
   var all=new List<string>();
   while(cursor!=0)all.AddRange(LocalStore.Page(ref cursor,40));
   if(all.Count!=101||all[0]!="100"||all.Last()!="0")throw new Exception("pages");
  }finally{
   File.Delete(LocalStore.LogFile);File.Delete(path);
   File.Delete(Path.Combine(folder,"nova.txt"));File.Delete(Path.Combine(folder,"estudos","copia.txt"));
   if(Directory.Exists(Path.Combine(folder,"estudos")))Directory.Delete(Path.Combine(folder,"estudos"));
   Directory.Delete(folder);
  }
 }
 static async Task AddonCheck(string url){
  var c=new Config{mode=2};var token=System.Threading.CancellationToken.None;
  Func<string,bool> fail=detail=>{throw new Exception("unexpected consent");};
  var t=(await new ExtensionCatalog(url).Discover(token)).Single(x=>x.name=="somar");
  c.catalogs.Add("Teste",url);c.addons.Add(t);
  const string args="{\"a\":17,\"b\":25}";
  c.computer.rules["search"]=0;
  if(!(await t.Execute(c,args,false,false,fail,token)).StartsWith("Ação bloqueada"))throw new Exception("denied");
  c.computer.rules["search"]=2;
  if(await t.Execute(c,args,false,false,d=>false,token)!="Operação cancelada.")throw new Exception("declined");
  t.permission=2;c.mode=1;
  if(!(await t.Execute(c,args,false,false,fail,token)).StartsWith("Ação bloqueada"))throw new Exception("mode");
  c.mode=2;c.computer.rules["summarize"]=2;
  string output=await t.Execute(c,args,true,false,fail,token);
  Console.Error.WriteLine("MCP: "+output);
  if(!output.Contains("42"))throw new Exception("bad call");
 }
 // Reference output from the original C# recorder. Never use the live microphone.
 static void SpeechParity(){
  int[] levels={0,279,280,900,6000,11000,32768};
  string[] expected={
   "54AF2945CB7DC41AA63C9AB1CDA8B705AEB448EFF3B6F3205F187B81509E5B7A",
   "A232B48ADEC6E6144DAE9943178D63D860237D4FF5D5ED2A3AE0F679C7FD9957",
   "CFA15BB06AA0663206A3D85D259EA21A0EDEC9CE10A838FD8D78A13C7C03829F",
   "573214C2058778A1F9FC6459EC699407CEF168F22732CD294150DB1D46F56354",
   "D452E036AA8BC4C95B5389A7391A56887AFFCC03FE80B23EED233884FB303B08",
   "6688041F65BA4D03D3844403C4EE42E1A1D305246A69004D70102879777C322E",
   "88F9AE83DE741D7D2F728ED2748A813D5CEA15CD1413C251870A938842B25C79"
  };
  string path=LocalStore.Scratch(".wav");
  try{
   for(int n=0;n<levels.Length;n++){
    using(var w=new BinaryWriter(File.Create(path))){
     w.Write(new byte[12]);w.Write(0x61746164);w.Write(100000);
     for(int i=0;i<50000;i++)w.Write((short)(i>13000&&i<27000?-levels[n]:0));
    }
    if(Recorder.PrepareSpeech(path)!=(n>=2))throw new Exception("Speech gate "+n);
    using(var sha=System.Security.Cryptography.SHA256.Create()){
     if(BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","")!=expected[n])throw new Exception("PCM mismatch "+n);
    }
   }
  }finally{File.Delete(path);}
 }
 static async Task PluginCheck(){
  var a=Addon.Package(bundle);var c=new Config();c.addons.Add(a);var token=System.Threading.CancellationToken.None;
  if(await a.Execute(c,"Meu texto",false,false,d=>false,token)!="Operação cancelada.")throw new Exception("consent");
  var result=await a.Execute(c,"Café com pão",false,false,d=>true,token);
  if(!result.StartsWith("3 palavras"))throw new Exception("js: "+result);
  a.code="function run(x){return typeof require+':'+typeof System+':'+typeof fetch;}";
  if(await a.Execute(c,"",false,false,d=>true,token)!="undefined:undefined:undefined")throw new Exception("host");
  a.code="function run(x){while(true){} }";
  try{await a.Execute(c,"",false,false,d=>true,token);throw new Exception("unlimited");}catch(Exception e){if(e.Message=="unlimited")throw;}
  var mod=c.bubbleModule;
  string upper="function run(text) { return text.toUpperCase(); }";
  ModuleCode.Replace(mod,mod.code,upper);
  if(await ModuleCode.BubbleText(c,"olá")!="olá")throw new Exception("pending");
  mod.permission=2;
  if(await ModuleCode.BubbleText(c,"olá")!="OLÁ")throw new Exception("format");
  try{ModuleCode.Replace(mod,upper,"invalid");throw new Exception("invalid module");}catch(ArgumentException){}
  if(mod.code!=upper||mod.previous!=ModuleCode.Original)throw new Exception("atomic");
  ModuleCode.Replace(mod,upper,mod.previous);
  if(mod.permission!=1||mod.code!=ModuleCode.Original)throw new Exception("restore");
  mod.code="function run(t){throw Error();}";mod.permission=2;
  if(await ModuleCode.BubbleText(c,"seguro")!="seguro")throw new Exception("fallback");
  mod.permission=0;
  try{ModuleCode.Replace(mod,mod.code,upper);throw new Exception("blocked");}catch(InvalidOperationException){}
  c.addons.Clear();
  if(a.Rule(c)!=0)throw new Exception("removed plugin");
 }
 static async Task TestSkill(Fox ui){
  var listener=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);
  listener.Start();
  string before=ui.cfg.url;
  try{
   ui.cfg.url="http://127.0.0.1:"+((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
   ui.cfg.skills.Add("Revisar","Corrigir texto curto");
   ui.cfg.disabledSkills.Add("Revisar");
   if(!(await ui.Reply("/habilidade Revisar | ola")).StartsWith("Ação bloqueada"))throw new Exception("disabled");
   ui.cfg.disabledSkills.Clear();
   Func<string,string,string,Task> respond=(first,second,answerText)=>Task.Run(()=>{
    using(var client=listener.AcceptTcpClient())
    using(var stream=client.GetStream()){
     string head="";while(!head.EndsWith("\r\n\r\n")&&head.Length<8192)head+=(char)stream.ReadByte();
     int count=int.Parse(System.Text.RegularExpressions.Regex.Match(head,@"(?i)Content-Length:\s*(\d+)").Groups[1].Value);
     string request=Encoding.UTF8.GetString(new BinaryReader(stream).ReadBytes(count));
     if(!request.Contains(first)||!request.Contains(second))throw new Exception("skill request");
     var bytes=Encoding.UTF8.GetBytes("{\"choices\":[{\"message\":{\"content\":\""+answerText+"\"}}]}");
     var header=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nConnection: close\r\nContent-Length: "+bytes.Length+"\r\n\r\n");
     stream.Write(header,0,header.Length);stream.Write(bytes,0,bytes.Length);
    }
   });
   var answer=respond("Corrigir texto curto","ola","Olá!");
   if(await ui.Reply("/habilidade Revisar | ola")!="Olá!")throw new Exception("skill");
   await answer;
   answer=respond("function run","Maiúsculas","function run(text){return text.toUpperCase();}");
   var generated=await ui.GenerateModule(ModuleCode.Original,"Maiúsculas");
   await answer;
   if(await new Addon{code=generated}.RunScript("ação",System.Threading.CancellationToken.None)!="AÇÃO")throw new Exception("module generation");
   var plugin=Addon.Package(bundle);plugin.permission=2;
   ui.cfg.addons.Add(plugin);
   if(!ui.PlannerPrompt().Contains(plugin.id)||!ui.PlannerPrompt().Contains("Revisar"))throw new Exception("tool list");
   if(!(await ui.Reply("/usar "+plugin.id+" | Pipa e raposa")).StartsWith("3 palavras"))throw new Exception("chat plugin");
   LocalStore.Persist(ui.cfg);
   var read=json.Deserialize<Config>(LocalStore.ReadSettings(LocalStore.file));
   if(read.addons.Single().id!=plugin.id||read.skills.Count!=1)throw new Exception("extension storage");
  }finally{ui.cfg.url=before;listener.Stop();}
 }
 static void TestAgentServices(){
  var listener=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);
  listener.Start();
  try{
   string url="http://127.0.0.1:"+((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
   var service=Task.Run(()=>{
    var replies=new[]{"{\"version\":\"2\",\"urls\":[]}","{}","{\"healthy\":true,\"version\":\"1\"}","{\"id\":1,\"result\":{\"protocolVersion\":\"2025-06-18\"}}","","{\"id\":2,\"result\":{\"tools\":[{\"name\":\"calendar\",\"inputSchema\":{}}]}}","{\"plugins\":[{\"id\":\"demo\",\"state\":{\"status\":\"active\"}}]}"};
    int i=0;
    foreach(var route in new[]{"GET /api/info","GET /api/info","GET /global/health","POST /mcp","POST /mcp","POST /mcp","GET /api/plugin"}){
     using(var client=listener.AcceptTcpClient())
     using(var stream=client.GetStream()){
      var input=new StreamReader(stream,Encoding.ASCII);
      if(!input.ReadLine().StartsWith(route+" "))throw new Exception("route "+route);
      string header;int count=0;
      while(!string.IsNullOrEmpty(header=input.ReadLine())){
       if(header.StartsWith("Authorization:",StringComparison.OrdinalIgnoreCase))throw new Exception("unexpected auth");
       if(header.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase))count=int.Parse(header.Substring(15));
      }
      if(count>0)input.ReadBlock(new char[count],0,count);
      string body=replies[i++];
      byte[] bytes=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nConnection: close\r\nContent-Length: "+body.Length+"\r\n\r\n"+body);
      stream.Write(bytes,0,bytes.Length);
     }
    }
   });
   var verify=Task.Run(async ()=>{
    if(!(await ServerInfo(url)).EndsWith("2")||!(await ServerInfo(url)).EndsWith("1"))throw new Exception("server info");
    if((await new ExtensionCatalog(url+"/mcp").Names()).Single()!="calendar")throw new Exception("catalog");
    if(!(await Plugins(url)).Contains("demo"))throw new Exception("plugins");
   });
   if(!Task.WaitAll(new[]{service,verify},15000))throw new Exception("test timeout");
  }finally{listener.Stop();}
 }
 static IEnumerable<Button> ActionButtons(DependencyObject root){
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
   var child=VisualTreeHelper.GetChild(root,i);var button=child as Button;
   if(button!=null&&(string)button.Tag=="actions")yield return button;
   foreach(var b in ActionButtons(child))yield return b;
  }
 }
 static bool TestDiscovery(){
  var server=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);
  server.Start();
  try{
   string url="http://127.0.0.1:"+((System.Net.IPEndPoint)server.LocalEndpoint).Port;
   var responder=Task.Run(()=>{
    foreach(string route in new[]{"/models","/v1/models"}){
     using(var client=server.AcceptTcpClient())
     using(var stream=client.GetStream()){
      var reader=new StreamReader(stream);
      if(reader.ReadLine()!="GET "+route+" HTTP/1.1")return false;
      bool auth=false;string line;
      while(!string.IsNullOrEmpty(line=reader.ReadLine()))if(line=="Authorization: Bearer test")auth=true;
      if(!auth)return false;
      bool found=route=="/v1/models";
      string body=found?"{\"data\":[{\"id\":\"chat-a\"},{\"id\":\"chat-b\"}]}":"{}";
      var bytes=Encoding.ASCII.GetBytes("HTTP/1.1 "+(found?"200 OK":"404 Not Found")+"\r\nConnection: close\r\nContent-Type: application/json\r\nContent-Length: "+body.Length+"\r\n\r\n"+body);
      stream.Write(bytes,0,bytes.Length);
     }
    }
    return true;
   });
   var call=Task.Run(()=>ProviderApi.Discover(url,"test"));
   return call.Wait(6000)&&call.Result.Item1==url+"/v1"&&call.Result.Item2.Count==2&&responder.Result;
  }finally{server.Stop();}
 }
 [STAThread] static int Main(string[] args){
  if(args.Length>1&&args[0]=="--voice-time"){
   foreach(string name in args.Skip(1)){
    string wav=LocalStore.Scratch(".wav");
    try{
     File.Copy(name,wav);
     var sw=System.Diagnostics.Stopwatch.StartNew();
     if(!Recorder.PrepareSpeech(wav))return 210;
     Console.Error.WriteLine("PCM "+new FileInfo(wav).Length);
     var text=Recorder.LocalSpeech(wav);
     Console.Error.WriteLine(sw.ElapsedMilliseconds+" ms "+text+" | confirmar="+SpokenTasks.UnclearMinutes(text));
     if(string.IsNullOrWhiteSpace(text))return 211;
    }finally{File.Delete(wav);}
   }
   return 0;
  }
  if(args.Length==1&&args[0]=="--icon"){
   var canvas=new Canvas();Art.Draw(canvas,6,4,false);
   var pixels=new uint[32*22];
   ((System.Windows.Media.Imaging.BitmapSource)((Image)canvas.Children[0]).Source).CopyPixels(pixels,128,0);
   var scaled=new uint[256*256];
   for(int y=0;y<176;y++)for(int x=0;x<256;x++)scaled[(y+40)*256+x]=pixels[y/8*32+x/8];
   var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
   png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(System.Windows.Media.Imaging.BitmapSource.Create(256,256,96,96,PixelFormats.Bgra32,null,scaled,1024)));
   using(var ms=new MemoryStream()){
    png.Save(ms);
    using(var b=new BinaryWriter(File.Create("Pipa.ico"))){
     b.Write(new byte[]{0,0,1,0,1,0,0,0,0,0,1,0,32,0});b.Write((int)ms.Length);b.Write(22);b.Write(ms.ToArray());
    }
   }
   return 0;
  }
  if(args.Length==1&&args[0]=="--plugin-worker")return Addon.Worker();
  try{
   System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
   if(args.Length==0)return 0;
   if(args[0].StartsWith("--agenda-")){
    LocalStore.file=Path.Combine(LocalStore.storage,"agenda-fixture.dat");
    WindowsAgenda.Active=true;
    if(args[0]=="--agenda-seed"){
     WindowsAgenda.Register();
     var at=DateTime.Now.AddMinutes(1);
     var c=new Config{localOnly=true};
     foreach(string name in new[]{"Teste • Água & café","Teste • Agenda"})c.items.Add(Agenda.Make(new Proposal{title=name,date=Agenda.Key(at),time=at.ToString("HH:mm"),daily=name.Contains("Água")}));
     if(args.Length==2&&args[1]=="once")c.items.RemoveAll(x=>x.daily);
     LocalStore.Persist(c);WindowsAgenda.Refresh(c);
     Console.Error.WriteLine(WindowsAgenda.Error??WindowsAgenda.Stamp(at));return WindowsAgenda.Error==null?0:1;
    }
    if(args[0]=="--agenda-cancel"){
     var c=json.Deserialize<Config>(LocalStore.ReadSettings(LocalStore.file));
     c.reminders=false;LocalStore.Persist(c);
     WindowsAgenda.Refresh(c);
     WindowsAgenda.Refresh(c);
     if(WindowsAgenda.Error!=null){Console.Error.WriteLine(WindowsAgenda.Error);return 1;}
     return 0;
    }
    if(args[0]=="--agenda-advance"){
     var c=json.Deserialize<Config>(LocalStore.ReadSettings(LocalStore.file));
     var item=c.items.Single(t=>t.snooze!="");
     if(!c.items.First().Finished(c.items.First().date)||item.done)return 1;
     item.snooze=WindowsAgenda.Stamp(DateTime.Now.AddMinutes(1));
     LocalStore.Persist(c);WindowsAgenda.Refresh(c);Console.Error.WriteLine(item.snooze);return 0;
    }
    if(args[0]=="--agenda-state"){
     var cfg=json.Deserialize<Config>(LocalStore.ReadSettings(LocalStore.file));
     foreach(var t in cfg.items)Console.Error.WriteLine(t.title+" done="+t.Finished(t.date)+" snooze="+t.snooze+" next="+t.Finished(Agenda.Key(DateTime.Today.AddDays(1))));
     return 0;
    }
    if(args[0]=="--agenda-voice"){
     string spoken=Recorder.LocalSpeech(Path.GetFullPath(args[1]));var plan=SpokenTasks.Parse(spoken.Trim(),DateTime.Now);
     Console.Error.WriteLine(spoken+" => "+json.Serialize(plan));
     return plan!=null&&plan.daily&&plan.time=="08:00"&&plan.title=="Tomar água"?0:1;
    }
    WindowsAgenda.Active=true;
    if(args[0]=="--agenda-deliver"){WindowsAgenda.Deliver();return 0;}
    if(args[0]=="--agenda-init")return WindowsAgenda.RegisterAgenda();
    return args.Length==2&&args[0]=="--agenda-action"?WindowsAgenda.ApplyNotification(args[1]):2;
   }
   if(args[0]=="--mcp-real"){Task.Run(()=>AddonCheck(args[1])).GetAwaiter().GetResult();return 0;}
   if(args[0]=="--mcp-learn"){
    Task.Run(async ()=>{
     var token=System.Threading.CancellationToken.None;
     var client=new ExtensionCatalog("https://learn.microsoft.com/api/mcp");
     var t=(await client.Discover(token)).Single(x=>x.name=="microsoft_docs_search");
     var c=new Config();c.catalogs.Add("Microsoft Learn",t.endpoint);c.addons.Add(t);c.computer.rules["search"]=1;
     var result=await t.Execute(c,"{\"query\":\"WPF TextBlock LineHeight\"}",false,false,d=>d.Contains("microsoft_docs_search"),token);
     Console.Error.WriteLine(Addon.Clip(result,250));if(!result.Contains("learn.microsoft.com"))throw new Exception("empty");
    }).GetAwaiter().GetResult();return 0;
   }
   if(args[0]=="--speech-actions"){
    var expected=new[]{"open","screen","browse","mouse","keyboard"};
    for(int i=0;i<expected.Length;i++){
     string text=Recorder.LocalSpeech(Path.GetFullPath("fala-pipa"+i+".wav"));
     string arg;var tool=DesktopTools.Resolve(text,out arg);
     Console.Error.WriteLine(text+" -> "+(tool==null?"?":tool.Id));
     if(tool==null||tool.Id!=expected[i])return 70+i;
    }
    return 0;
   }
   if(args[0]=="--window-test"){
    var app=new Application();
    var form=new Window{Width=440,Height=240,Topmost=true,Title="Pipa • teste de entrada local",WindowStartupLocation=WindowStartupLocation.CenterScreen};
    var body=new StackPanel{Margin=new Thickness(25)};form.Content=body;
    var input=new TextBox{Height=42};body.Children.Add(input);
    var button=new Button{Content="Validar controle Pipa",Height=42};body.Children.Add(button);
    bool clicked=false;button.Click+=delegate{clicked=true;};
    int code=61;
    form.ContentRendered+=async delegate{
     try{
      var target=new WindowAction{Handle=new System.Windows.Interop.WindowInteropHelper(form).Handle,ProcessId=System.Diagnostics.Process.GetCurrentProcess().Id};
      await Task.Delay(500);form.Activate();input.Focus();
      var image=await Task.Run(()=>target.ReadFrame());
      Console.Error.WriteLine("capture bytes="+Convert.FromBase64String(image).Length);
      Console.Error.WriteLine("IsActive="+form.IsActive+" input="+input.IsKeyboardFocused);await target.Focus();
      await Task.Run(()=>target.TypeText("Teste café"));
      await Task.Delay(200);
      if(input.Text!="Teste café")throw new Exception("typing failed");
      Console.Error.WriteLine("typing ok");
      await Task.Run(()=>target.Click("Validar controle Pipa"));
      await Task.Delay(250);
      if(!clicked)throw new Exception("click failed");
      code=0;
     }catch(Exception e){Console.Error.WriteLine(e);}
     finally{form.Close();}
    };
    app.Startup+=delegate{form.Show();};app.Run();return code;
   }
   if(args[0]=="--reader-test"){
    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
    int code=52;
    app.Startup+=async delegate{
     try{
      using(var stop=new System.Threading.CancellationTokenSource()){
       var result=await new Reader(stop).Run("https://example.org/",new ComputerSettings(),q=>false);
       Console.Error.WriteLine(result.Substring(0,Math.Min(170,result.Length)));
       if(result.Contains("Example Domain")||result.Contains("documentation examples"))code=0;
      }
      if(args.Length>1&&args[1]=="memory"){
       using(var cancel=new System.Threading.CancellationTokenSource())
       using(var light=new Reader(cancel)){
        var manual=light.LightWindow(new ComputerSettings());
        await Task.Delay(180);
        var active=app.Windows.OfType<Window>().Single(t=>t.IsVisible&&t.Title.Contains("Navegador privado"));
        active.UpdateLayout();RenderWindow(active,"lite");
        var root=(DockPanel)active.Content;
        var address=((DockPanel)root.Children[0]).Children.OfType<TextBox>().Single();
        address.Text="https://example.org/";
        ((DockPanel)root.Children[0]).Children.OfType<Button>().Single(b=>(string)b.Content=="Ir").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var body=(StackPanel)((ScrollViewer)root.Children[2]).Content;
        for(int retry=0;retry<60&&body.Children.OfType<Viewbox>().Any();retry++)await Task.Delay(200);
        if(!body.Children.OfType<TextBox>().Any(t=>t.Text.Contains("documentation examples")||t.Text.Contains("Example Domain")))throw new Exception("light window");
        active.Close();await manual;
       }
       using(var stop=new System.Threading.CancellationTokenSource())
       using(var visual=new Reader(stop)){
        await visual.CheckNativeBrowser();
       }
       int[] ids;
       int[] own={System.Diagnostics.Process.GetCurrentProcess().Id};
       long start=PrivateMB(own);
       using(var liteStop=new System.Threading.CancellationTokenSource())
       using(var lite=new Reader(liteStop)){
        var timer=System.Diagnostics.Stopwatch.StartNew();
        string content=await lite.ReadLight("https://example.org/");
        if(!content.Contains("documentation examples")&&!content.Contains("Example Domain"))throw new Exception("lite web");
        Console.Error.WriteLine("Text mode ms "+timer.ElapsedMilliseconds+" process delta MB "+(PrivateMB(own)-start));
       }
       using(var stop=new System.Threading.CancellationTokenSource())
       using(var r=new Reader(stop)){
        var watch=System.Diagnostics.Stopwatch.StartNew();
        string first=await r.Observe("https://example.org/");
        if(!first.Contains("Example Domain")&&!first.Contains("documentation examples"))throw new Exception("observe");
        ids=r.Processes();
        Console.Error.WriteLine("first ms "+watch.ElapsedMilliseconds+" processes "+ids.Length+" private MB "+PrivateMB(ids));
        watch.Restart();
        await r.Observe("https://example.org/");
        Console.Error.WriteLine("second ms "+watch.ElapsedMilliseconds+" private MB "+PrivateMB(r.Processes()));
       }
       await Task.Delay(4000);
       Console.Error.WriteLine("closed private MB "+PrivateMB(ids));
      }else if(args.Length>1){
       using(var stop=new System.Threading.CancellationTokenSource()){
        var reader=new Reader(stop){Diagnostic=Console.Error.WriteLine};
        var result=await reader.Run("energia solar",new ComputerSettings{engine=1},q=>true);
        Console.Error.WriteLine(result.Substring(0,Math.Min(310,result.Length)));
        Console.Error.WriteLine("pages="+reader.PagesRead);
        if(reader.PagesRead<2)code=55;
        using(var lightStop=new System.Threading.CancellationTokenSource())
        using(var lite=new Reader(lightStop)){
         var config=new ComputerSettings{engine=2};
         var output=await lite.SearchOnly(DesktopTools.SearchUrl(config,"energia solar"),q=>false);
         if(!output.Contains("https://")||!output.ToLowerInvariant().Contains("solar"))throw new Exception("DuckDuckGo");
         Console.Error.WriteLine("DuckDuckGo OK");
         LocalStore.file=LocalStore.Scratch(".dat");
         try{
          var chat=new Fox();
          using(var stream=Template(0))chat.w=(Window)XamlReader.Load(stream);
          chat.cfg.computer.autonomous=true;
          chat.cfg.computer.engine=1;
          chat.cfg.computer.rules["search"]=2;
          var response=await chat.Reply("Pipa, você pode pesquisar na internet sobre energia solar?");
          if(!response.Contains("https://")||!response.Contains("Resultados para"))throw new Exception("chat search");
          chat.cfg.computer.rules["search"]=0;
          if(!(await chat.Reply("Pesquise energia solar")).StartsWith("Ação bloqueada"))throw new Exception("blocked");
          Console.Error.WriteLine("Chat + permissões OK");
         }finally{if(File.Exists(LocalStore.file))File.Delete(LocalStore.file);}
         var manual=lite.LightWindow(config,DesktopTools.SearchUrl(config,"energia solar"));
         var active=app.Windows.OfType<Window>().Single(t=>t.IsVisible&&t.Title.Contains("Navegador privado"));
         var body=(StackPanel)((ScrollViewer)((DockPanel)active.Content).Children[2]).Content;
         for(int j=0;j<90&&!body.Children.OfType<Button>().Any();j++)await Task.Delay(180);
         if(!body.Children.OfType<Button>().Any())throw new Exception("No result cards");
         active.UpdateLayout();RenderWindow(active,"web");
         active.Close();await manual;
        }
       }
      }
     }catch(Exception e){code=52;Console.Error.WriteLine(e);}
     finally{app.Shutdown();}
    };
    app.Run();return code;
   }
   if(args.Length>0&&args[0]=="--wiki-test"){
    var result=DesktopTools.Wiki(new ComputerSettings(),"raposa").GetAwaiter().GetResult();
    return result.Contains("https://pt.wikipedia.org/wiki/")?0:50;
   }
   if(args.Length>0&&args[0]=="--nvidia-test"){
    var live=ProviderApi.Discover(ProviderApi.Nvidia,"").GetAwaiter().GetResult();
    Console.Error.WriteLine("NVIDIA models: "+live.Item2.Count);
    return live.Item2.Count>0?0:14;
   }
   if(args.Length==2&&(args[0]=="--test-write"||args[0]=="--test-read")){
    Guid token=Guid.Parse(args[1]);
    LocalStore.file=Path.Combine(LocalStore.storage,"check-"+token.ToString("N")+".dat");
    if(args[0]=="--test-write"){
     var check=new Fox();LocalStore.Persist(new Config{model="first"});
     var old=ProtectedData.Protect(Encoding.UTF8.GetBytes("Uação de teste"),null,DataProtectionScope.CurrentUser);
     if(LocalStore.DecodeChat(Convert.ToBase64String(old))!="Uação de teste")return 211;
     File.WriteAllBytes(LocalStore.file,old);
     if(LocalStore.ReadSettings(LocalStore.file)!="Uação de teste")return 212;
     LocalStore.Persist(new Config{model="second",key=token.ToString()});
     LocalStore.AppendChat("Olá, Pipa!\nTeste",true);
     LocalStore.AppendChat("Oi! Como posso ajudar?",false);return 0;
    }
    var result=json.Deserialize<Config>(LocalStore.ReadSettings(LocalStore.file));
    var lines=File.ReadAllLines(LocalStore.LogFile);
    File.Delete(LocalStore.file);File.Delete(LocalStore.LogFile);
    if(lines.Length!=2||LocalStore.DecodeChat(lines[0])!="UOlá, Pipa!\nTeste"||LocalStore.DecodeChat(lines[1])!="POi! Como posso ajudar?")return 20;
    if(Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(lines[1]),null,DataProtectionScope.CurrentUser))!="POi! Como posso ajudar?")return 214;
    return result.model=="second"&&result.key==token.ToString()?0:17;
   }
   if(args.Length>0&&args[0]=="--studio-test"){
    LocalStore.file=LocalStore.Scratch(".dat");
    try{
     var ui=new Fox();
     using(var source=Template(0))ui.w=(Window)XamlReader.Load(source);
     ui.companion=new NativePet(ui){IsHitTestVisible=false};
     ui.w.Opacity=0;ui.w.ShowActivated=false;ui.w.ShowInTaskbar=false;
     ui.InitializeStudio();ui.studio.Opacity=0;ui.studio.ShowInTaskbar=false;
     ui.studio.WindowState=WindowState.Normal;ui.studio.Width=1152;ui.studio.Height=720;
     ui.ConnectStudio();ui.SetupDismiss();ui.ready=true;ui.Get<ComboBox>("provider").SelectedIndex=0;ui.T("model").Text=ui.cfg.model;ui.T("url").Text=ui.cfg.url;ui.T("style").Text=ui.cfg.style;ui.Get<CheckBox>("mic").IsChecked=true;ui.T("seconds").Text="5";ui.T("font").Text="15";ui.SetupAgent();ui.Switcher();ui.Tasks();ui.OpenChat();ui.Tab(false);
     ui.EnterStudio();ui.studio.UpdateLayout();
     ui.T("noteTopic").Text="Café";ui.T("noteText").Text="Sem açúcar";
     ui.B("saveNote").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     if(ui.noteDraft.Count!=1||ui.cfg.notes.Count!=0)return 141;
     ui.T("findNote").Text="acucar";
     var notes=ui.Get<StackPanel>("notesList").Children;
     ((Button)notes[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     ui.T("noteText").Text="Com leite";ui.UpdateNote(false);
     if(ui.noteDraft.Single().detail!="Com leite"||notes[0] is Button)return 142;
     ui.EditNote(ui.noteDraft.Single());ui.UpdateNote(true);ui.T("findNote").Clear();
     if(ui.noteDraft.Count!=0)return 143;
     if(args.Length==2&&(args[1]=="timing"||args[1]=="semantic"||args[1]=="reports"||args[1]=="routing"||args[1]=="live")){
      var loop=new DispatcherFrame();Exception problem=null;
      ui.w.Dispatcher.BeginInvoke(new Action(async ()=>{try{if(args[1]=="reports")await TestReports(ui);else if(args[1]=="live")await TestLive(ui);else if(args[1]=="semantic"||args[1]=="timing")await TestSemantic(ui,args[1]=="timing");else await TestRouting(ui);}catch(Exception e){problem=e;}finally{loop.Continue=false;}}));
      Dispatcher.PushFrame(loop);
      if(problem!=null)throw problem;
      return 0;
     }
     if(args.Length==2&&args[1]=="goal"){
     var frame=new DispatcherFrame();Exception failure=null;
     ui.w.Dispatcher.BeginInvoke(new Action(async ()=>{try{await TestGoal(ui);}catch(Exception e){failure=e;}finally{frame.Continue=false;}}));
     Dispatcher.PushFrame(frame);
     if(failure!=null)throw failure;
     return 0;
    }
    if(args.Length==2&&args[1]=="render")Render(ui,"home");
     ui.Draft.Text="Quanto é 4 + 5?";ui.SendDraft();
     if(ui.history.Count!=2||ui.Draft.Text!="")return 25;
     string copied=null;ui.copyMessage=value=>copied=value;
     var cards=ui.Get<StackPanel>("messages").Children;
     foreach(Border card in cards){
      var copy=((Grid)card.Child).Children.OfType<Button>().Single();
      if(copy.Opacity!=0||copy.Width>24)return 115;
      copy.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      if(copied!=((bool)card.Tag?"Quanto é 4 + 5?":"9"))return 116;
     }
     if(args.Length==2&&args[1]=="render")Render(ui,"copy");
     ui.cfg.computer.autonomous=true;
     if(ui.Reply("Quanto é 25% de 80?").GetAwaiter().GetResult()!="20")return 103;
     ui.cfg.computer.autonomous=false;
     ui.ApplyPlan(new List<Proposal>{new Proposal{action="create",title="Comprar pão",date=Agenda.Today,time="08:30",daily=true}});
     ui.Page("taskScroll");if(ui.cfg.items.Count!=1)return 26;
     if(args.Length==2&&args[1]=="render"){Render(ui,"agenda");ui.EditTask(null,false);Render(ui,"nova");
      var boxes=ui.AgendaBody.Children.OfType<TextBox>().ToList();
      boxes[0].Text="Estudar inglês";boxes[1].Text="Estudos";boxes[3].Text="16:00";
      var buttons=ui.AgendaBody.Children.OfType<WrapPanel>().Single();((Button)buttons.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      if(ui.cfg.items.Count!=2||ui.cfg.items[1].daily||ui.cfg.items[1].category!="Estudos")return 106;
      Render(ui,"agenda");}
     ui.ToggleDone(ui.cfg.items[0],Agenda.Today);
     if(!ui.cfg.items[0].Finished(Agenda.Today)||ui.cfg.items[0].Finished(Agenda.Key(DateTime.Today.AddDays(1))))return 104;
     ui.cfg.computer.rules["mouse"]=0;ui.SetAccess(1,2);
     if(ui.cfg.computer.Permission("mouse")!=0||ui.cfg.computer.Permission("search")!=2||ui.cfg.computer.Permission("keyboard")!=1)return 105;
     if(args.Length==2&&args[1]=="render"){
      ui.Page("thread");ui.studio.UpdateLayout();ui.AccessMenu();
      var access=ui.D("workMode").ContextMenu;access.UpdateLayout();RenderView(access,"approval");access.IsOpen=false;
      var clock=System.Diagnostics.Stopwatch.StartNew();ui.cfg.computer.autonomous=true;
      for(int i=0;i<1000;i++)if(ui.Reply("quanto é 13 vezes 7?").GetAwaiter().GetResult()!="91")return 107;
      Console.Error.WriteLine("1000 respostas locais sem interface em "+clock.Elapsed.TotalMilliseconds+" ms");ui.cfg.computer.autonomous=false;
     }
     ui.Page("options");ui.studio.UpdateLayout();
     if(args.Length==2&&args[1]=="render"){
      Render(ui,"settings");
      foreach(var page in new[]{"extensions","projects","server","models"}){
       ui.Go(page);ui.studio.UpdateLayout();Render(ui,page);
      }
      foreach(var tab in new[]{"computer","privacy","audio","api"}){
       ui.Go(tab);ui.studio.UpdateLayout();Render(ui,tab);
       if(tab=="privacy"&&(!ui.B("save").IsVisible||ui.Get<StackPanel>("privacyGroup").Children.Count!=2||!ui.T("style").IsVisible))return 173;
      }
     }
     ui.cfg.key="fixture";ui.providerListDirty=true;ui.Go("api");
     var forms=ui.Get<StackPanel>("savedProviders").Children.OfType<Expander>().ToArray();
     forms[0].IsExpanded=true;ui.studio.UpdateLayout();
     if(ui.Get<PasswordBox>("key").Password!="fixture")return 91;
     forms[1].IsExpanded=true;ui.studio.UpdateLayout();
     if(forms[0].IsExpanded||ui.Get<PasswordBox>("key").Password!=""||ui.T("url").Text!=ProviderApi.Nvidia)return 92;
     if(args.Length==2&&args[1]=="render")Render(ui,"provider-open");
     forms.Last().IsExpanded=true;
     if(!ui.Get<Expander>("advancedProvider").IsExpanded||ui.T("url").Text!="")return 93;
     ui.Section("agent");
     if(ui.Get<PasswordBox>("key").Password!="fixture")return 94;
     ui.Page("thread");ui.studio.UpdateLayout();
     if(args.Length==2&&args[1]=="render")Render(ui,"chat");
     LocalStore.AppendChat("Legado",true);
     foreach(var name in new[]{"Organizar a semana","Ideias para o site","Lista de compras","Estudar inglês","Viagem de férias","Receitas para hoje"}){
      ui.D("fresh").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      ui.Message(name,true);ui.Message("Podemos começar.",false);
     }
     ui.indexed=false;ui.Recent();
     if(ui.chats.Count!=8||ui.Desk<StackPanel>("recents").Children.Count!=5)return 81;
     ui.D("past").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));ui.studio.UpdateLayout();
     if(args.Length==2&&args[1]=="render")Render(ui,"archive");
     foreach(var parent in new FrameworkElement[]{ui.Desk<StackPanel>("recents"),ui.Desk<ListBox>("chatList")}){
      var b=ActionButtons(parent).First();
      b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      if(b.ContextMenu==null||b.ContextMenu.Items.Count!=5)return 95;
      if(args.Length==2&&args[1]=="render"){
       b.ContextMenu.UpdateLayout();
       if(b.ContextMenu.ActualWidth>0)RenderView(b.ContextMenu,"actions");
      }
      b.ContextMenu.IsOpen=false;
     }
     var sample=ui.chats.Single(c=>c.Title=="Quanto é 4 + 5?");
     ui.EditChat(sample,()=>sample.Update("Plano de pesquisa",true,"Estudos"));
     var saved=ChatRecord.Read().Single(c=>c.FileName==sample.FileName);
     if(saved.Title!="Plano de pesquisa"||!saved.Pinned||saved.Project!="Estudos")return 96;
     ui.Archive("Estudos");ui.studio.UpdateLayout();
     if(ui.Desk<ListBox>("chatList").Items.Count!=1)return 97;
     ui.Archive(null);ui.studio.UpdateLayout();
     if(args.Length==2&&args[1]=="render")Render(ui,"pinned");
     sample.Update("Teste removido",false,"");sample.Delete();
     if(File.Exists(sample.FileName)||File.Exists(sample.FileName+".meta"))return 98;
     ui.chats.Remove(sample);ui.Recent();
     ui.Desk<TextBox>("filterChats").Text="semana";
     if(ui.Desk<ListBox>("chatList").Items.Count!=1)return 82;
     var selected=ui.chats.Single(c=>c.Title=="Organizar a semana");
     ui.ResumeChat(selected);
     if(ui.history.Count!=2||ui.Get<StackPanel>("messages").Children.Count!=2)return 83;
     ui.Message("Continuar",true);ui.Message("Combinado.",false);
     if(ui.chats.First()!=selected||ui.chats.Count!=7||File.ReadAllLines(selected.FileName).Length!=4)return 84;
     ui.ResumeChat(ui.chats.Single(c=>c.FileName==LocalStore.LogFile));
     if(ui.history.Count!=0||ui.Get<StackPanel>("messages").Children.Count!=1)return 85;
     ui.D("fresh").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     ui.cfg.saveHistory=false;ui.Message("Temporário",true);
     if(ui.activeChat!=null||ChatRecord.Read().Count()!=7)return 86;
     ui.D("fresh").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     ui.studio.UpdateLayout();
     if(args.Length==2&&args[1]=="render")Render(ui,"recent");
     ui.Draft.Text="rascunho";ui.LeaveStudio();ui.EnterStudio();
     if(ui.Draft.Text!="rascunho")return 27;
     var extFrame=new DispatcherFrame();Exception fault=null;
     ui.w.Dispatcher.BeginInvoke(new Action(async ()=>{try{await TestSkill(ui);}catch(Exception ex){fault=ex;}finally{extFrame.Continue=false;}}));
     Dispatcher.PushFrame(extFrame);if(fault!=null)throw fault;
     if(args.Length==2&&args[1]=="render"){
      foreach(int tab in new[]{0,1,3}){
       ui.extensionTab=tab;ui.Go("extensions");ui.studio.UpdateLayout();Render(ui,new[]{"skills","mcp","","plugins"}[tab]);
      }
      ui.Draft.Clear();ui.SelectAddon(ui.cfg.addons.First(),null);ui.studio.UpdateLayout();Render(ui,"attached");
     }
     ui.LeaveStudio();
     if(args.Length==2&&args[1]=="render"){
      ui.Visible("panel",true);ui.T("input").Clear();ui.OpenChat();
      ui.w.Show();ui.w.UpdateLayout();RenderWindow(ui.w,"chat");
      ui.PositionPet(new Rect(0,0,1200,800));
      ui.companion.Draw(6,4,false,PetState.Rest);ui.companion.Show();
      if(!ui.companion.Drawn||!ui.companion.IsVisible)return 99;
      ui.Bubble("Tudo pronto! Quer revisar o texto comigo?",50);
      if(!ui.companion.Speaking)return 99;
      var content=new StringBuilder(512);
      GetWindowText(GetDlgItem(ui.companion.MessageHandle,1),content,content.Capacity);
      if(content.ToString()!="Tudo pronto! Quer revisar o texto comigo?")return 99;

     }
     ui.w.Close();ui.companion.Close();
     return 0;
    }finally{
     Guid fixture;
     if(Guid.TryParseExact(Path.GetFileNameWithoutExtension(LocalStore.file),"N",out fixture)&&Directory.Exists(ChatRecord.Folder)){
      foreach(var chat in ChatRecord.Read())if(chat.FileName!=LocalStore.LogFile)chat.Delete();
      Directory.Delete(ChatRecord.Folder);
     }
     File.Delete(LocalStore.LogFile);File.Delete(LocalStore.file);
    }
   }
   if(args.Length>0&&args[0]=="--watch-test"){
    var watch=new PageWatch{url="https://example.org/",enabled=true};
    var rule=new Config{watch=watch};
    if(watch.Allowed(rule)||PageWatch.Valid("https://localhost/")||PageWatch.Valid("https://example.org/?token=a"))return 152;
    rule.computer.rules["browse"]=2;
    if(!watch.Allowed(rule))return 153;
    var page=LitePage.Fetch(watch.url,System.Threading.CancellationToken.None,true).GetAwaiter().GetResult();
    if(page.Text.IndexOf("documentation examples",StringComparison.OrdinalIgnoreCase)<0&&page.Text.IndexOf("Example Domain",StringComparison.OrdinalIgnoreCase)<0){Console.Error.WriteLine(page.Text.Substring(0,Math.Min(150,page.Text.Length)));return 154;}
    if(watch.Accept(page.Text,DateTime.Now))return 157;
    var restored=json.Deserialize<Config>(json.Serialize(rule));
    if(restored.watch.Accept(page.Text,DateTime.Now)||!restored.watch.Accept(page.Text+" novo",DateTime.Now))return 155;
    restored.mode=1;
    if(restored.watch.Allowed(restored))return 156;
    Console.Error.WriteLine("HTML "+page.Text.Length+" caracteres. Leitura, comparação e política OK.");
    return 0;
   }
   if(args.Length>0&&args[0]=="--test"){
    string longPage=new string('a',18500)+" fim relevante";
    string excerpt=Passages(longPage,part=>part.Contains("relevante")?1:0);
    if(!excerpt.Contains("fim relevante")||excerpt.Length>3000||Passages("curto",part=>0)!="curto")return 207;
    if(!SpokenTasks.UnclearMinutes("Oi, me lembre amanhã às oito em beia da manhã")||
       SpokenTasks.UnclearMinutes("Pipa, me lembre às oito e meia")||SpokenTasks.UnclearMinutes("Me lembre em meia hora"))return 212;
    var adaptation=new Config();
    if(LitePage.LiveKind("Quem venceu ontem?")!="")return 206;
    for(int turn=0;turn<6;turn++)UpdateScores(adaptation,"Explique melhor com exemplos");
    if(adaptation.detailScore!=3||adaptation.exampleScore!=3)return 201;
    adaptation.adapt=false;UpdateScores(adaptation,"Seja breve");
    if(adaptation.detailScore!=3||Agent.Personality(adaptation).Contains("detalhadas"))return 202;
    string subject;
    if(SearchRequest("Vou verificar.\n{\"pesquisar\":\"consulta pública\"}",out subject)!="consulta pública")return 208;
    if(SearchRequest("{\"pesquisar\":\"informação\",\"tema\":\"Teste\"}",out subject)!="informação"||subject!="Teste")return 203;
    if(SearchRequest("{\"pesquisar\":\"x\",\"action\":\"open\"}",out subject)!=null)return 204;
    try{SearchRequest("{\"pesquisar\":\"teste@teste.com\"}",out subject);return 205;}catch(ArgumentException){}
    using(var stream=Template(0)){
     var window=(Window)XamlReader.Load(stream);
     for(int i=0;i<=4;i++)Art.Draw(new Canvas(),i,i,i==4);
     if(ProviderApi.Base("http://localhost:11434/v1/")!="http://localhost:11434/v1")return 2;
     try{ProviderApi.Base("http://example.org");return 3;}catch{}
     LocalStore.file=LocalStore.Scratch(".dat");
     if(ProviderApi.ChatBase("https://api.deepseek.com/v1/chat/completions/")!="https://api.deepseek.com/v1")return 8;
     if(IsDrag(new Vector(0,0))||!IsDrag(new Vector(25,0)))return 9;
     if(ClampPet(new Point(-10,900),new Rect(0,0,1280,720))!=new Point(0,645))return 10;
     if(ProviderApi.ParseModels("{\"models\":[{\"name\":\"local\"}]}").Single()!="local")return 11;
     if(window.FindName("expand")!=null||window.FindName("toggle")!=null||Template(2)==null)return 22;
     try{ProviderApi.Route("/v1/../models");return 23;}catch(ArgumentException){}
     try{ProviderApi.CleanKey("abc\r\ndef");return 24;}catch(ArgumentException){}
     var config=new Config{memory="teste-privado"};
     var quiet=new Config{silenceStart="22:00",silenceEnd="07:30"};
     ActivityLog.Validate(quiet.silenceStart,quiet.silenceEnd);
     if(!ActivityLog.Quiet(quiet,DateTime.Today.AddHours(22))||!ActivityLog.Quiet(quiet,DateTime.Today)||ActivityLog.Quiet(quiet,DateTime.Today.AddHours(7.5)))return 165;
     quiet.silenceStart="06:00";
     if(ActivityLog.Quiet(quiet,DateTime.Today)||!ActivityLog.Quiet(quiet,DateTime.Today.AddHours(7)))return 166;
     try{ActivityLog.Validate("26:00","");return 167;}catch(ArgumentException){}
     for(int i=0;i<40;i++)ActivityLog.Add(quiet,"Teste",i.ToString());
     if(quiet.activity.Count!=32||!quiet.activity.First().EndsWith("39"))return 168;
     var daily=new Fox();
     daily.cfg.items.Add(new Item{title="Depois",date=Agenda.Today,time="15:00"});
     daily.cfg.items.Add(new Item{title="Primeiro",daily=true,date="2020-01-01",time="09:00"});
     daily.cfg.items.Add(new Item{title="Oculto",date=Agenda.Today,done=true});
     daily.cfg.items.Add(new Item{title="Antigo",date="2020-01-01"});
     var brief=daily.Reply("Pipa, o que tenho hoje?").GetAwaiter().GetResult();
     if(brief.Contains("Oculto")||!brief.Contains("Primeiro")||brief.IndexOf("Primeiro")>brief.IndexOf("Depois")||!brief.Contains("outros dias: 1")||daily.history.Count!=0)return 150;
     var canvas=new Canvas();
     var frames=new HashSet<string>();
     foreach(PetState state in Enum.GetValues(typeof(PetState))){
      Art.Draw(canvas,8,4,state==PetState.Listening,state);
      var pixels=new byte[32*22*4];
      ((System.Windows.Media.Imaging.BitmapSource)((Image)canvas.Children[0]).Source).CopyPixels(pixels,128,0);
      if(!frames.Add(Convert.ToBase64String(pixels)))return 151;
     }
     var memoryTest=new Config();
     var note=new MemoryNote{topic="Café",detail="Sem açúcar",project="P1"};
     memoryTest.notes=Recall.Change(memoryTest.notes,null,note);
     if(Recall.Context(memoryTest,"cafe","P1")!="")return 144;
     memoryTest.shareNotes=true;
     if(Recall.Context(memoryTest,"cafe","P2")!=""||Recall.Context(memoryTest,"chuva","P1")!=""||Recall.Context(memoryTest,"crie uma tarefa café","P1")!="")return 145;
     try{Recall.Change(memoryTest.notes,null,new MemoryNote{topic="CAFE",detail="teste",project="P1"});return 146;}catch(Exception){}
     try{
      LocalStore.Persist(memoryTest);
      var restored=json.Deserialize<Config>(LocalStore.ReadSettings(LocalStore.file));
      if(!Recall.Context(restored,"cafe","P1").Contains("Sem açúcar"))return 147;
     }finally{File.Delete(LocalStore.file);}
     var turns=Enumerable.Range(0,18).Select(i=>new Turn{role=i%2==0?"user":"assistant",content=i==1?"floresta":"turno "+i}).ToList();
     if(Recall.History(turns,"floresta").Count()!=7||Recall.History(turns,"mar").Count()!=6)return 148;
     if(Agent.Instructions(config,"crie uma tarefa").Contains(config.memory))return 30;
     var proposal=Agent.Parse("{\"actions\":[{\"action\":\"create\",\"title\":\"Revisar\"},{\"action\":\"create\",\"title\":\"Publicar\"}]}");
     try{Agent.Apply(config,proposal,c=>{throw new IOException();});return 31;}catch(IOException){}
     if(config.items.Count!=0||config.activity.Count!=0)return 32;
     Agent.Apply(config,proposal,c=>{});
     if(config.items.Count!=2||config.activity.Count!=1)return 33;
     try{Agent.Check(config,proposal);return 34;}catch(ArgumentException){}
     proposal.RemoveAt(1);proposal[0].action="complete";
     config.mode=1;
     try{Agent.Check(config,proposal);return 35;}catch(ArgumentException){}
     config.mode=2;config.allowComplete=false;
     try{Agent.Check(config,proposal);return 36;}catch(ArgumentException){}
     config.allowComplete=true;Agent.Apply(config,proposal,c=>{});
     if(!config.items[0].done)return 37;
     proposal[0].action="other";
     try{Agent.Check(config,proposal);return 38;}catch(ArgumentException){}
     var call=new {tool_calls=new[]{new {type="function",function=new {name="propose_tasks",arguments="{\"actions\":[{\"action\":\"create\",\"title\":\"A\"}]}"}}}};
     var mock=(Dictionary<string,object>)json.DeserializeObject(json.Serialize(call));
     if(Agent.Parse(Agent.Response(mock,true)).Count!=1)return 39;
     try{Agent.Response(mock,false);return 40;}catch(ArgumentException){}
     config.nativeTools=true;
     if(!json.Serialize(Agent.Request(config,"crie uma tarefa",new List<object>())).Contains("propose_tasks"))return 41;
     SpeechParity();TestComputer();TestAgentServices();Task.Run(()=>PluginCheck()).GetAwaiter().GetResult();
     if(!TestDiscovery())return 12;
     string silent=LocalStore.Scratch(".wav");
     try{
      using(var writer=new BinaryWriter(File.Create(silent))){
       writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(32012);
       writer.Write(Encoding.ASCII.GetBytes("WAVEdata"));writer.Write(32000);writer.Write(new byte[32000]);
      }
      if(Recorder.PrepareSpeech(silent))return 18;
      // Exercise both ends of the decoder context without truncating long speech.
      if(!Recorder.DecodeOptions(160044).Contains("-ac 320 ")||Recorder.DecodeOptions(960044).Contains("-ac "))return 213;
     }finally{File.Delete(silent);}
     if(args.Length==2){
      string sample=LocalStore.Scratch(".wav");
      string transcript;
      try{
       File.Copy(args[1],sample);
       if(!Recorder.PrepareSpeech(sample))return 16;
       transcript=Recorder.LocalSpeech(sample);
      }finally{File.Delete(sample);}
      if(!transcript.Contains("comprar café"))return 15;
     }
     var test=new Fox{w=window};
     var sampleTime=new DateTime(2026,12,23,14,30,0);
     var voice1=SpokenTasks.Parse("Pipa, me lembre de tomar água todos os dias às oito da manhã.",sampleTime);
     var voice2=SpokenTasks.Parse("Crie uma tarefa para amanhã às 15:30, ligar para a Ana.",sampleTime);
     var voice3=SpokenTasks.Parse("Me avise daqui a 20 minutos para desligar o forno",sampleTime);
     if(voice1==null||!voice1.daily||voice1.time!="08:00"||voice1.title!="Tomar água"||
        voice2==null||voice2.title!="Ligar para a Ana"||voice2.date!="2026-12-24"||voice2.time!="15:30"||
        voice3==null||voice3.time!="14:50"||voice3.title!="Desligar o forno")return 111;
     if(SpokenTasks.Parse("O que é um lembrete?",sampleTime)!=null||SpokenTasks.Parse("Me lembre de estudar às 25:00",sampleTime)!=null)return 112;
     var timeline=new Config();var routine=Agenda.Make(voice1);timeline.items.Add(routine);
     routine.SetDone("2026-12-24",true);
     if(WindowsAgenda.Upcoming(timeline,sampleTime).Single().At!=new DateTime(2026,12,25,8,0,0))return 113;
     routine.snoozeDay="2026-12-25";routine.snooze="202612251015";
     var alarms=WindowsAgenda.Upcoming(timeline,sampleTime).ToList();
     if(alarms.Count!=2||alarms[0].At!=new DateTime(2026,12,25,10,15,0)||alarms[1].At!=new DateTime(2026,12,26,8,0,0))throw new Exception("Snooze parity");
     var once=new Config();once.items.Add(Agenda.Make(voice2));
     var exact=new DateTime(2026,12,24,15,30,0);
     if(WindowsAgenda.Upcoming(once,exact).Single().At!=exact||WindowsAgenda.Upcoming(once,exact.AddTicks(1)).Any())throw new Exception("Reminder boundary");
     timeline.reminders=false;if(WindowsAgenda.Upcoming(timeline,sampleTime).Any())return 114;
     var legacyItem=json.Deserialize<Item>("{\"title\":\"Ler\",\"done\":true}");
     if(!legacyItem.On(Agenda.Today)||!legacyItem.Finished(Agenda.Today))return 108;
     foreach(string bad in new[]{"25:61","00:60","24:00"})try{Agenda.CheckTime(bad);return 109;}catch(ArgumentException){}
     var series=Agenda.Make(new Proposal{title="Estudar",daily=true,date="2026-12-20",time="12:30"});
     series.SetDone("2026-12-24",true);
     series=json.Deserialize<Item>(json.Serialize(series.Copy()));
     if(series.On("2026-12-19")||series.Finished("2026-12-25")||!series.Finished("2026-12-24")||series.time!="12:30")return 110;
     if(Instant("Quanto é 12 × 8?")!="96"||Instant("Que horas são?")==null||Instant("Qual o sentido da vida?")!=null)return 21;
     test.companion=new NativePet(test){Position=new Point(600,200)};
     test.Bubble("Teste",10);
     if(!test.companion.Speaking)return 99;
     test.Silence();
     var ids=ProviderApi.ParseModels("{\"data\":[{\"id\":\"b\"},{\"id\":\"a\"},{\"id\":\"b\"}]}");
     test.ShowModels(ids,ids);
     if(test.Selected().Count!=2||test.T("model").Text!="a")return 5;
     test.ResetModels();
     if(test.B("fetch").Visibility!=Visibility.Collapsed)return 6;
     test.Get<PasswordBox>("key").Password="teste";test.ResetModels();
     if(test.B("fetch").Visibility!=Visibility.Visible)return 7;
     try{
      test.cfg.key="teste-local";
      LocalStore.Persist(test.cfg);
      test.cfg.model="modelo-teste";
      Agent.Apply(test.cfg,new List<Proposal>{new Proposal{action="create",title="Comprar café"}},LocalStore.Persist);
      var saved=json.Deserialize<Config>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(LocalStore.file),null,DataProtectionScope.CurrentUser)));
      if(saved.model!="modelo-teste"||saved.key!="teste-local"||saved.items[0].title!="Comprar café")return 4;
     }finally{File.Delete(LocalStore.file);}
     return 0;
    }
   }
   return 2;
  }catch(Exception e){Console.Error.WriteLine(e);return 1;}
 }
}

internal sealed partial class Reader {
 [DllImport("user32.dll")] static extern IntPtr GetDlgItem(IntPtr handle,int id);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool SetWindowText(IntPtr handle,string text);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr a,IntPtr b);
 internal async Task CheckNativeBrowser(){
  var manual=Manual(new ComputerSettings(),"");
  if(!await browser.Ready.Task)throw new Exception("WebView2 indisponível");
  var hwnd=browser.Handle;
  IntPtr edit=GetDlgItem(hwnd,13);
  if(edit==IntPtr.Zero||!SetWindowText(edit,"example.org"))throw new Exception("Endereço ausente");
  browser.Navigation=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
  SendMessage(edit,0x102,(IntPtr)13,IntPtr.Zero);
  var loaded=browser.Navigation.Task;
  if(await Task.WhenAny(loaded,Task.Delay(18000))!=loaded||!await loaded||browser.Source!="https://example.org/")throw new Exception("Falha na barra de endereço");
  SendMessage(GetDlgItem(hwnd,12),0xF5,IntPtr.Zero,IntPtr.Zero);
  if(await Task.WhenAny(manual,Task.Delay(4000))!=manual)throw new Exception("Falha ao fechar navegador");
  await manual;
  Console.Error.WriteLine("Native address + Enter + close OK");
 }
}
