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
 static readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=16777216};
 Config cfg=new Config();
 Window w;
 bool ready,busy,recording;
 PetState activity;
 int reactionUntil;
 void React(PetState state){
  activity=state;reactionUntil=tick+28;
  awake=tick+450;
 }
 void OfferBrief(){
  if(!WindowsAgenda.Active||!ready||openAgenda||!cfg.dailyBrief||!cfg.show||ActivityLog.Quiet(cfg,DateTime.Now)||cfg.lastBrief==Agenda.Today)return;
  string previous=cfg.lastBrief;
  cfg.lastBrief=Agenda.Today;
  try{LocalStore.Persist(cfg);}
  catch(Exception){cfg.lastBrief=previous;Status("Não consegui registrar o resumo diário.");return;}
  React(PetState.Reply);
  Bubble(Companion.Brief(cfg,DateTime.Now),cfg.seconds*10);
 }
 readonly System.Diagnostics.Stopwatch animationClock=System.Diagnostics.Stopwatch.StartNew();
 int tick{get{return (int)(animationClock.ElapsedMilliseconds/100);}}
 int rise,awakeUntil;
 DispatcherTimer animationTimer;
 static readonly TimeSpan normal=TimeSpan.FromMilliseconds(100);
 int awake {
  get{return awakeUntil;}
  set{
   awakeUntil=value;
   if(value>tick)ResumeFrames();
  }
 }
 void ResumeFrames(){
  if(animationTimer==null||companion==null||!companion.IsVisible)return;
  if(animationTimer.Interval!=normal)animationTimer.Interval=normal;
  if(!animationTimer.IsEnabled)animationTimer.Start();
 }
 readonly DispatcherTimer dismiss=new DispatcherTimer();
 Action placeBubble;

 T Get<T>(string n) where T:class{
  var found=w.FindName(n);
  if(found!=null)return (T)found;
  LoadPanel();
  return (T)panelRoot.FindName(n);
 }
 Button B(string n){return Get<Button>(n);}
 TextBox T(string n){return Get<TextBox>(n);}
 void Visible(string n,bool yes){Get<UIElement>(n).Visibility=yes?Visibility.Visible:Visibility.Collapsed;}
 void Status(string s){if(panelPending){logError=s;return;}Get<TextBlock>("status").Text=s;SyncStudio();}
 IEnumerable<CheckBox> Choices(){return Get<StackPanel>("choices").Children.Cast<CheckBox>();}
 List<string> Selected(){return Choices().Where(x=>x.IsChecked==true).Select(x=>(string)x.Tag).ToList();}
 void UpdateChoices(){
  var ids=Selected();
  Get<TextBlock>("count").Text=ids.Count+" de "+Choices().Count()+" selecionados";
  if(!ids.Contains(T("model").Text))T("model").Text=ids.FirstOrDefault()??"";
  B("all").Content=ids.Count==Choices().Count()?"Desmarcar todos":"Selecionar todos";
 }
 void ShowModels(IEnumerable<string> ids,List<string> selected){
  var list=Get<StackPanel>("choices");list.Children.Clear();
  var checkedIds=new HashSet<string>(selected,StringComparer.Ordinal);
  foreach(string id in ids){
   var box=new CheckBox{Foreground=Brushes.White,Tag=id,Content=new TextBlock{Text=id,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=265},ToolTip=id,IsChecked=checkedIds.Contains(id),Margin=new Thickness(0,3,0,3)};
   box.Click+=delegate{UpdateChoices();};list.Children.Add(box);
  }
  Visible("catalog",list.Children.Count>0);
  if(list.Children.Count>0)UpdateChoices();
 }
 int revision;
 void ResetModels(){
  revision++;string key=Get<PasswordBox>("key").Password.Trim();
  bool suggest=key.StartsWith("nvapi-",StringComparison.OrdinalIgnoreCase)&&!T("url").Text.StartsWith(ProviderApi.Nvidia,StringComparison.OrdinalIgnoreCase);
  Visible("useNvidia",suggest);Visible("report",false);
  Visible("fetch",!suggest&&(key!=""||Get<ComboBox>("provider").SelectedIndex==1));
  Visible("catalog",false);Get<StackPanel>("choices").Children.Clear();
 }
 void Report(string message){
  Status(message);Get<TextBlock>("report").Text=message;Visible("report",true);
 }
 async void Fetch(bool chat=false){
  pendingCatalogs++;
  int version=revision;
  var current=cfg;
  B("fetch").IsEnabled=B("refresh").IsEnabled=false;Report("Consultando modelos…");
  try{
   string key=ProviderApi.CleanKey(chat?cfg.key:Get<PasswordBox>("key").Password);
   string url=ProviderApi.ChatBase(chat?cfg.url:T("url").Text);
   if(key==""&&!new Uri(url).IsLoopback)throw new Exception("Informe a chave da API.");
   var route=ProviderApi.Route(chat?cfg.route:T("route").Text);
   var result=await ProviderApi.Discover(url,key,chat?cfg.auth:Get<ComboBox>("auth").SelectedIndex,route);
   string info=result.Item1==ProviderApi.Nvidia&&route==""?"Catálogo público NVIDIA. O acesso é verificado ao conversar.":new Uri(result.Item1).Host;
   if(version!=revision||current!=cfg)return;
   var ids=result.Item2;
   if(ids.Count==0){Report("O provedor devolveu uma lista vazia.");return;}
   if(chat){
    string previous=cfg.url;var old=cfg.models;
    cfg.url=result.Item1;cfg.models=ids;
    if(!ids.Contains(cfg.model))ids.Add(cfg.model);
    try{LocalStore.Persist(cfg);}catch{cfg.url=previous;cfg.models=old;throw;}
    Switcher();
    if(T("url").Text==previous&&Get<PasswordBox>("key").Password==key){
     T("url").Text=cfg.url;Get<PasswordBox>("key").Password=key;ShowModels(ids,ids);
    }
    Report("Modelos atualizados. "+info);
   }else{
    T("url").Text=result.Item1;Get<PasswordBox>("key").Password=key;
    ShowModels(ids,ids);
    Report(ids.Count+" modelos. "+info+" Salve para usar no chat.");
    Get<Border>("catalog").BringIntoView();
   }
  }catch(Exception e){if(version==revision)Report(e is TaskCanceledException?"Tempo esgotado. Confira a conexão.":"Falha na busca. "+e.GetBaseException().Message);}
  finally{pendingCatalogs--;B("fetch").IsEnabled=B("refresh").IsEnabled=true;ReleaseChatWhenHidden();}
 }
 void Switcher(){
  var active=Get<ComboBox>("active");
  if(!cfg.models.Contains(cfg.model))cfg.models.Insert(0,cfg.model);
  active.ItemsSource=cfg.models;active.SelectedItem=cfg.model;
  Visible("switcher",ready);Visible("refresh",ready&&cfg.key!="");
 }
 void Save(){
  if(busy||recording)return;
  if(!ready&&providerOpen==null){Section("api");Status("Expanda um provedor para configurar a IA.");return;}
  try{
   var c=new Config{agendaIds=cfg.agendaIds,defaultTime=cfg.defaultTime,reminders=cfg.reminders,hideDone=cfg.hideDone,addons=cfg.addons,bubbleModule=cfg.bubbleModule,connections=cfg.connections,catalogs=cfg.catalogs,disabledSkills=cfg.disabledSkills,mcpEndpoint=cfg.mcpEndpoint,computer=ReadComputer(),nativeTools=Get<CheckBox>("tools").IsChecked==true,mode=chosenMode,activity=cfg.activity,allowCreate=Get<CheckBox>("canCreate").IsChecked==true,allowComplete=Get<CheckBox>("canComplete").IsChecked==true,
    saveHistory=Get<CheckBox>("keepChat").IsChecked==true,useMemory=Get<CheckBox>("remember").IsChecked==true,memory=T("memory").Text.Trim(),provider=Get<ComboBox>("provider").SelectedIndex,url=ProviderApi.ChatBase(T("url").Text),model=T("model").Text.Trim(),key=ProviderApi.CleanKey(Get<PasswordBox>("key").Password),auth=Get<ComboBox>("auth").SelectedIndex,route=ProviderApi.Route(T("route").Text),
    voice=T("voice").Text.Trim(),vkey=ProviderApi.CleanKey(Get<PasswordBox>("vkey").Password),stt=T("stt").Text.Trim(),style=T("style").Text,
    mic=Get<CheckBox>("mic").IsChecked==true,show=Get<CheckBox>("show").IsChecked==true,items=cfg.items};
   if(c.key.StartsWith("nvapi-")&&new Uri(c.url).Host!="integrate.api.nvidia.com")throw new Exception("Selecione NVIDIA NIM para esta chave.");
   if(c.voice!="")c.voice=ProviderApi.Base(c.voice);
   if(c.model==""||(!new Uri(c.url).IsLoopback&&c.key=="")||(c.mic&&c.voice!=""&&c.stt==""))throw new Exception("Preencha o modelo, a chave para IA remota e o modelo de voz se ativado.");
   if(!int.TryParse(T("seconds").Text,out c.seconds)||c.seconds<2||c.seconds>120||!int.TryParse(T("font").Text,out c.font)||c.font<12||c.font>24)throw new Exception("Verifique a duração e o tamanho da letra.");
   c.models=providerOpen==null&&cfg.url==c.url&&!Choices().Any()?cfg.models.ToList():Selected();
   if(!c.models.Contains(c.model))c.models.Insert(0,c.model);
   if(c.url==cfg.url&&c.key==cfg.key){
    if(c.models.Contains(cfg.lightModel))c.lightModel=cfg.lightModel;
    if(c.models.Contains(cfg.reserveModel))c.reserveModel=cfg.reserveModel;
   }
   c.profiles=new List<Profile>(cfg.profiles);
   if(ready&&c.url!=cfg.url&&!c.profiles.Any(p=>p.url==cfg.url))c.profiles.Add(Profile.From(cfg));
   c.profiles.RemoveAll(p=>p.url==c.url);
   c.skills=cfg.skills;
   c.adapt=Get<CheckBox>("adapt").IsChecked==true;c.detailScore=c.adapt?cfg.detailScore:0;c.exampleScore=c.adapt?cfg.exampleScore:0;
   c.notes=noteDraft.ToList();c.shareNotes=Get<CheckBox>("shareNotes").IsChecked==true;
   c.dailyBrief=Get<CheckBox>("dailyBrief").IsChecked==true;c.quiet=Get<CheckBox>("quiet").IsChecked==true;c.lastBrief=cfg.lastBrief;
   c.watch=cfg.watch;
   c.silenceStart=T("silenceStart").Text.Trim();c.silenceEnd=T("silenceEnd").Text.Trim();
   ActivityLog.Validate(c.silenceStart,c.silenceEnd);
   c.reports=cfg.reports;
   LocalStore.Persist(c);
   history.Clear();
   cfg=c;Get<TextBlock>("learned").Text=Agent.Preference(c);ready=true;ShowApprovals();providerListDirty=true;Switcher();if(full)RefreshNavigation();awake=tick+450;Visible("bubble",false);Tab(false);if(full)Page("thread");Status("Salvo. Envie uma mensagem para testar a IA.");
   ScheduleWatch();RefreshQueue();settingsDirty=false;
  }catch(Exception e){Status(e.Message);}
 }
 void Tab(bool prefs){
  Visible("save",prefs);Visible("prefs",prefs);Visible("talk",!prefs);


 }
 void SetupDismiss(){dismiss.Tick+=delegate{
  dismiss.Stop();Visible("bubble",false);
  if(!busy&&!recording&&!full&&panelPending&&reading==null)awake=0;
 };}
 void Bubble(string s,int duration){
  if(full){Status(s);return;}
  var b=Get<TextBlock>("speech");b.FontSize=cfg.font;b.LineHeight=Math.Ceiling(cfg.font*1.42);b.Text=s;
  dismiss.Stop();
  Visible("bubble",true);((ScrollViewer)b.Parent).ScrollToTop();
  if(placeBubble!=null)placeBubble();
  if(!recording){
   dismiss.Interval=TimeSpan.FromMilliseconds(duration*100.0);
   dismiss.Start();
  }
 }
 long earlier;
 string logError;
 void LoadEarlier(bool restoreContext=false){
  var scroll=Get<ScrollViewer>("scroll");
  double height=scroll.ExtentHeight;
  List<string> page;
  try{page=LocalStore.Page(ref earlier,40,activeChat.FileName);}catch(IOException){Status("Não consegui ler o histórico.");return;}
  foreach(string record in page){
   try{
    string entry=LocalStore.DecodeChat(record);
    Message(entry.Substring(1),entry[0]=='U',true);
    if(restoreContext&&activeChat.FileName!=LocalStore.LogFile&&history.Count<20)
     history.Insert(0,new Turn{role=entry[0]=='U'?"user":"assistant",content=entry.Substring(1)});
   }catch(Exception){logError="Não consegui abrir uma mensagem antiga.";}
  }
  Visible("older",earlier>0);

  scroll.UpdateLayout();
  scroll.ScrollToVerticalOffset(scroll.ExtentHeight-height);
 }
 void OlderClick(object sender,RoutedEventArgs e){LoadEarlier();}
 void OpenChat(){
  B("older").Click-=OlderClick;B("older").Click+=OlderClick;
  if(!ready)Message("Abra a tela cheia com F11 e escolha sua IA em Configurações.",false,true);
 }
 Action<string> copyMessage=Clipboard.SetText;
 Border MessageCard(TextBlock text,string raw,bool user,bool ephemeral){
  var grid=new Grid();
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  grid.Children.Add(text);
  var icon=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 5,4 H 13 V 13 H 5 Z M 9,2 V 1 H 1 V 10 H 3"),Stroke=Brushes.WhiteSmoke,StrokeThickness=1.25,StrokeLineJoin=PenLineJoin.Round,Width=15,Height=15};
  var copy=new Button{Content=icon,ToolTip="Copiar mensagem",Width=24,Height=24,Margin=new Thickness(5,0,0,0),Opacity=0,Padding=new Thickness(0),Background=Brushes.Transparent,BorderThickness=new Thickness(0),VerticalAlignment=VerticalAlignment.Bottom,HorizontalContentAlignment=HorizontalAlignment.Center,Cursor=Cursors.Hand};
  copy.SetValue(System.Windows.Automation.AutomationProperties.NameProperty,"Copiar mensagem");
  Grid.SetColumn(copy,1);grid.Children.Add(copy);
  var card=new Border{DataContext=raw,Tag=user,ToolTip=ephemeral?"Ação local":null,Child=grid,CornerRadius=new CornerRadius(10),Padding=new Thickness(9),Margin=new Thickness(user?30:0,3,user?0:30,3)};
  Action visible=()=>{copy.Opacity=card.IsMouseOver||copy.IsKeyboardFocused?1:0;};
  card.MouseEnter+=delegate{visible();};card.MouseLeave+=delegate{visible();};
  copy.GotKeyboardFocus+=delegate{visible();};copy.LostKeyboardFocus+=delegate{visible();};
  var normalIcon=icon.Data;
  DispatcherTimer reset=null;
  copy.Click+=delegate{
   try{
    copyMessage(raw);
    icon.Data=Geometry.Parse("M 1,7 L 5,11 L 13,2");
    if(reset==null){
     reset=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1100)};
     reset.Tick+=delegate{reset.Stop();icon.Data=normalIcon;};
    }
    reset.Stop();reset.Start();
   }catch(System.Runtime.InteropServices.ExternalException){Status("Área de transferência ocupada. Tente novamente.");}
  };
  return card;
 }
 void Message(string s,bool user,bool replay=false,bool ephemeral=false){
  if(!replay&&!ephemeral&&cfg.saveHistory){
   try{RecordMessage(s,user);}catch(Exception){logError="Falha ao salvar o histórico. Confira a pasta Dados.";}
  }
  if(full&&!replay&&Desk<FrameworkElement>("thread").Visibility!=Visibility.Visible)Page("thread");
  var b=new TextBlock{Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap,FontSize=cfg.font,LineHeight=cfg.font*1.48};
  b.SetValue(System.Windows.Automation.AutomationProperties.NameProperty,(user?"Você. ":"Pipa. ")+s);
  if(!user){
   b.Inlines.Add(new System.Windows.Documents.Run("Pipa"){FontWeight=FontWeights.SemiBold,Foreground=Brushes.PeachPuff,FontSize=13});
   b.Inlines.Add(new System.Windows.Documents.LineBreak());
  }
  if(!user&&s.Contains("https://")){
   int cursor=0;
   foreach(System.Text.RegularExpressions.Match hit in System.Text.RegularExpressions.Regex.Matches(s,@"https://[^\s<>""\]\)]+")){
    string url=hit.Value.TrimEnd('.',',',';',':','!','?');
    if(!Reader.InformationLink(url))continue;
    b.Inlines.Add(new System.Windows.Documents.Run(s.Substring(cursor,hit.Index-cursor)));
    var link=new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run(url)){Foreground=Brushes.LightSkyBlue,ToolTip="Abrir no navegador da Pipa"};
    link.Click+=delegate{OpenBrowser(url);};b.Inlines.Add(link);cursor=hit.Index+url.Length;
   }
   b.Inlines.Add(new System.Windows.Documents.Run(s.Substring(cursor)));
  }else b.Inlines.Add(new System.Windows.Documents.Run(s));
  var children=Get<StackPanel>("messages").Children;
  children.Insert(replay?0:children.Count,MessageCard(b,s,user,ephemeral));
  if(!replay)Get<ScrollViewer>("scroll").ScrollToEnd();
  StyleMessage((Border)children[replay?0:children.Count-1]);
 }
 List<Turn> history=new List<Turn>();
 static string Instant(string s){
  if(s.Length>100)return null;
  string q=System.Text.RegularExpressions.Regex.Replace(s.ToLowerInvariant(),@"[\s,!?\.]+"," ").Trim();
  if(q.StartsWith("pipa "))q=q.Substring(5);
  if(q.EndsWith(" pipa"))q=q.Substring(0,q.Length-5);
  switch(q){
   case "oii":case "olá pipa":case "e aí":case "opa":case "oi":case "olá":case "ola":case "oi pipa":return "Oi! Como posso ajudar?";
   case "tudo bem":case "oi tudo bem":case "como você está":case "olá tudo bem":case "como vai":case "como você está se sentindo":return "Estou ótima! E você, como está?";
   case "obrigado":case "obrigada":case "valeu":return "Por nada!";
   case "bom dia":return "Bom dia! Como posso ajudar?";
   case "boa tarde":return "Boa tarde! Como posso ajudar?";
   case "boa noite":return "Boa noite! Como posso ajudar?";
   case "que horas sao":case "que horas são agora aqui":case "qual o horário":case "que horas são":case "que horas são agora":case "qual é a hora":return "Agora são "+DateTime.Now.ToString("HH:mm")+".";
   case "que dia e hoje":case "qual a data de hoje":case "que dia da semana é hoje":case "que dia é hoje":case "qual é a data de hoje":return "Hoje é "+DateTime.Today.ToString("dddd, d 'de' MMMM 'de' yyyy",new System.Globalization.CultureInfo("pt-BR"))+".";
  }
  var match=System.Text.RegularExpressions.Regex.Match(q,@"^(?:quanto (?:é|e|dá|da|são) |calcule )?(-?\d{1,9})\s*(mais|menos|vezes|dividido por|% de|por cento de|[+*/x×÷-])\s*(-?\d{1,9})$");
  if(!match.Success)return null;
  decimal a=decimal.Parse(match.Groups[1].Value),b=decimal.Parse(match.Groups[3].Value);
  string op=match.Groups[2].Value;
  if(op=="mais")op="+";
  if(op=="menos")op="-";
  if(op=="vezes"||op=="x")op="*";
  if(op=="% de"||op=="por cento de")return (a*b/100).ToString(new System.Globalization.CultureInfo("pt-BR"));
  if(op=="dividido por")op="/";
  if((op=="/"||op=="÷")&&b==0)return "Não dá para dividir por zero.";
  decimal value=op=="+"?a+b:op=="-"?a-b:op=="*"||op=="×"?a*b:a/b;
  return value.ToString(new System.Globalization.CultureInfo("pt-BR"));
 }
 static bool QuickQuestion(string s){
  return s.Length<=180&&System.Text.RegularExpressions.Regex.IsMatch(s,@"(?i)^(?:o que (?:é|significa)|quem (?:foi|é)|qual (?:é )?a capital|como se (?:escreve|diz)|quanto (?:é|dá)|qual a diferença entre)\s")&&!System.Text.RegularExpressions.Regex.IsMatch(s,@"(?i)\b(?:tela|arquivo|janela|pesquise|abra|clique|navegue|site|internet|hoje)\b");
 }
 async Task<string> Reply(string s,string known=null,bool routed=false,DesktopTool tool=null,string argument=null){
  Learn(cfg,s);
  if(Companion.WantsBrief(s))return Companion.Brief(cfg,DateTime.Now);
  if(s.StartsWith("/usar ",StringComparison.OrdinalIgnoreCase))return await InvokeAddon(s.Substring(6),false,false,System.Threading.CancellationToken.None);
  if(s.StartsWith("/habilidade ",StringComparison.OrdinalIgnoreCase))return await RunSkill(s.Substring(12));
  string answer=routed?known:Instant(s);
  if(answer==null){

  if(s.Equals("/pendentes",StringComparison.OrdinalIgnoreCase)||System.Text.RegularExpressions.Regex.IsMatch(s,@"(?i)^(quais são (as )?minhas tarefas( pendentes)?|listar tarefas|mostre minhas tarefas)\??$")){
   var open=cfg.items.Where(i=>!i.Finished(Agenda.Today)&&(!i.daily||i.On(Agenda.Today))).Select(i=>"• "+i.title+" "+i.time).ToArray();
   return open.Length==0?"Não há tarefas pendentes.":string.Join("\n",open);
  }
  if(cfg.mode==2&&cfg.allowCreate&&SpokenTasks.IsRequest(s)){
   var task=SpokenTasks.Parse(s,DateTime.Now);
   if(task!=null)return Review(new List<Proposal>{task});
  }
  if(!routed)tool=DesktopTools.Resolve(s,out argument);
  if(UsePlanner(s)&&!QuickQuestion(s)&&!SpokenTasks.IsRequest(s)&&(tool==null||tool.Id!="browse"&&tool.Id!="search"&&tool.Id!="wiki"))return await RunGoal(s);
  if(tool!=null)return await ExecuteComputer(tool,argument);
  if(s.StartsWith("/concluir ",StringComparison.OrdinalIgnoreCase))return ApplyPlan(new List<Proposal>{new Proposal{action="complete",title=s.Substring(10)}});
  if(s.StartsWith("/"))return "Comandos disponíveis:\n"+string.Join("\n",DesktopTools.All.Select(t=>t.Example))+"\n/pendentes · /concluir";
  }
  var user=new Turn{role="user",content=s};
  if(answer==null){
  var msgs=new List<object>{new {role="system",content=Agent.Instructions(cfg,s)+WebDecision(cfg)}};
  msgs.AddRange(Recall.History(history,s));
  var context=Recall.Context(cfg,s,MemoryProject());
  msgs.Add(context==""?user:new Turn{role="user",content=context+"\nPedido atual:\n"+s});
  dynamic data=await ChatModel(s,msgs);
  answer=Agent.Response((Dictionary<string,object>)data["choices"][0]["message"],Agent.Native(cfg,s));
  if(string.IsNullOrWhiteSpace(answer))throw new Exception("A IA devolveu uma resposta vazia.");
  answer=answer.Trim();
  string topic;string query=SearchRequest(answer,out topic);
  if(query!=null){
   if(cfg.mode!=2||cfg.computer.Permission("search")==0)return "A pesquisa está desativada.";
   answer=await ExecuteComputer(DesktopTools.All.First(t=>t.Id=="search"),query,()=>Discover(s,query,topic));
  }
  else if(cfg.mode==2&&Agent.Intent(s)&&(answer.StartsWith("{")||answer.StartsWith("```json"))){
   List<Proposal> plan;
   try{plan=Agent.Parse(answer);}catch(Exception){return "O modelo não devolveu um plano válido. Nenhuma ação foi aplicada.";}
   answer=Review(plan);
  }
  }
  history.Add(user);history.Add(new Turn{role="assistant",content=answer});
  if(history.Count>20)history.RemoveRange(0,2);
  return answer;
 }
 async Task<string> Transcribe(){
  string path=LocalStore.Scratch(".wav");
  try{
   Recorder.FinishAudio(path);
   if(!await Task.Run(()=>Recorder.PrepareSpeech(path)))return "";
   if(cfg.voice=="")return await Task.Run(()=>Recorder.LocalSpeech(path));
   var form=new MultipartFormDataContent();
   var audio=new ByteArrayContent(File.ReadAllBytes(path));audio.Headers.ContentType=new MediaTypeHeaderValue("audio/wav");
   form.Add(audio,"file","fala.wav");form.Add(new StringContent(cfg.stt),"model");
   File.Delete(path);
   dynamic data=await ProviderApi.Post(cfg.voice+"/audio/transcriptions",cfg.vkey,form);
   return (string)data["text"];
  }finally{if(File.Exists(path))File.Delete(path);}
 }
 void Lock(bool on){if(panelPending)return;Get<ComboBox>("active").IsEnabled=!on;B("send").IsEnabled=B("save").IsEnabled=!on;}
 async void Run(bool voice){
  if(busy||(!voice&&recording))return;
  if(!voice)EnsurePanel();
  if(!ready){if(full){Section("api");Page("options");Status("Configure e salve sua IA primeiro.");return;}if(voice)Bubble("Use F11 na barra para configurar a IA.",60);else Status("Abra a tela cheia com F11 para configurar a IA.");return;}
  awake=tick+450;
  if(voice&&!cfg.mic){Bubble("Ative a voz em Configurações.",45);return;}
  try{
   if(voice&&!recording){
    Recorder.BeginAudio();
    recording=true;Lock(true);Bubble("Ouvindo… clique de novo para enviar.",50);return;
   }
   busy=true;recording=false;Lock(true);activity=PetState.Thinking;
   if(voice)Bubble("Transcrevendo…",1200);
   string s;
   if(voice){
    // Stop recording immediately. Build chat controls while Whisper runs.
    var transcription=Transcribe();
    if(panelPending&&!transcription.IsCompleted){
     var load=w.Dispatcher.InvokeAsync(()=>{if(!closing)EnsurePanel();},DispatcherPriority.Background);
     await Task.WhenAll(transcription,load.Task);
    }
    s=await transcription;
    if(!string.IsNullOrWhiteSpace(s))EnsurePanel();
   }else s=T("input").Text.Trim();
   if(string.IsNullOrWhiteSpace(s)){if(voice)Bubble("Não ouvi a fala. Clique para tentar de novo.",60);Status("Nenhuma fala ou mensagem detectada.");return;}
   if(!voice)T("input").Clear();
   if(voice&&SpokenTasks.UnclearMinutes(s)){
    string warning="Não entendi os minutos. Pode repetir o pedido dizendo a hora e os minutos em números?";
    Message(s,true,false,true);Message(warning,false,false,true);Status(warning);
    if(!full&&cfg.show)Bubble(warning,cfg.seconds*10);
    return;
   }
   string display=s;
   if(full&&(selectedSkill!=null||selectedAddon!=null)){
    display=(selectedSkill??selectedAddon.name)+"   ·   "+s;
    s=(selectedSkill!=null?"/habilidade "+selectedSkill:"/usar "+selectedAddon.id)+" | "+s;
    ClearAddon();
   }
   string known=Instant(s);string arg=null;var action=known!=null?null:DesktopTools.Resolve(s,out arg);bool local=action!=null&&(!UsePlanner(s)||action.Id=="search"||action.Id=="browse"||action.Id=="wiki")||s.StartsWith("/usar ",StringComparison.OrdinalIgnoreCase)||s.StartsWith("/ajuda");
   bool brief=Companion.WantsBrief(s);
   local=local||brief;
   activity=Companion.ForTool(brief?"tasks":action==null?null:action.Id);
   Message(display,true, false,local);Status(brief?"Consultando agenda…":local?"Verificando permissões…":"Pensando…");
   if(known==null&&!full&&cfg.show&&(voice||!Get<Border>("panel").IsVisible))Bubble("Pensando…",1200);else Visible("bubble",false);
   string answer=await Reply(s,known,true,action,arg);Message(answer,false,false,local);React(PetState.Reply);Status(WindowsAgenda.Error??logError??"Pronta");
   if(!full&&cfg.show&&(voice||!Get<Border>("panel").IsVisible))Bubble(action!=null&&action.Id=="read"?"Arquivo disponível no chat.":await ModuleCode.BubbleText(cfg,answer),cfg.seconds*10);else Visible("bubble",false);
  }catch(Exception e){React(PetState.Trouble);Status(e.Message);Bubble(e.Message,80);}
  finally{busy=false;Lock(recording);awake=tick+450;SyncStudio();if(agendaIdle!=null)agendaIdle();ReleaseChatWhenHidden();}
 }
 static Point ClampPet(Point p,Rect area){
  return new Point(Math.Max(area.Left,Math.Min(p.X,area.Right-108)),Math.Max(area.Top,Math.Min(p.Y,area.Bottom-75)));
 }
 PetClicks petClicks;
 sealed class PetClicks {
  readonly DispatcherTimer pending=new DispatcherTimer(DispatcherPriority.Background);
  readonly Action single,expand;
  bool second;
  internal PetClicks(Action speak,Action open){
   single=speak;expand=open;
   pending.Tick+=delegate{pending.Stop();single();};
  }
  internal void Down(int count){
   second=count==2&&pending.IsEnabled;
   pending.Stop();
  }
  internal void Up(){
   if(second){second=false;expand();return;}
   pending.Interval=TimeSpan.FromMilliseconds(System.Windows.Forms.SystemInformation.DoubleClickTime);
   pending.Start();
  }
  internal void Cancel(){pending.Stop();second=false;}
 }
 static bool IsDrag(Vector d){
  return Math.Abs(d.X)>=SystemParameters.MinimumHorizontalDragDistance||Math.Abs(d.Y)>=SystemParameters.MinimumVerticalDragDistance;
 }
 void PositionPet(Window companion,Canvas fox,Rect area){
  string path=Path.ChangeExtension(LocalStore.file,"position");
  Point pos=new Point(area.Right-143,area.Bottom-93);
  try{
   string previous=File.Exists(path)?path:Path.ChangeExtension(LocalStore.legacy,"position");
   if(File.Exists(previous)){
    Point saved=Point.Parse(File.ReadAllText(previous));
    if(!double.IsNaN(saved.X)&&!double.IsNaN(saved.Y))pos=saved;
   }
  }catch(Exception){Status("Não foi possível recuperar a posição da Pipa.");}
  var sprite=Get<Viewbox>("sprite");var bubble=Get<Border>("bubble");
  var tip=Get<System.Windows.Shapes.Path>("tip");
  var flip=new ScaleTransform(-1,1);
  sprite.RenderTransformOrigin=new Point(0.5,0.5);
  bool leftSide=true;
  Action align=()=>{
   double x=Canvas.GetLeft(sprite),y=Canvas.GetTop(sprite)+39;
   double top=Math.Max(0,Math.Min(138-bubble.ActualHeight,y-bubble.ActualHeight/2));
   double edge=leftSide?x:x+108;
   Canvas.SetLeft(bubble,leftSide?edge-bubble.ActualWidth:edge);
   Canvas.SetTop(bubble,top);
   Canvas.SetLeft(tip,edge+(leftSide?-1:1));
   Canvas.SetTop(tip,y-8);
   tip.RenderTransform=leftSide?Transform.Identity:flip;
  };
  placeBubble=()=>{bubble.UpdateLayout();align();};
  bubble.SizeChanged+=delegate{align();};
  bubble.IsVisibleChanged+=delegate{tip.Visibility=bubble.Visibility;if(bubble.IsVisible)align();};
  Action<Point> move=p=>{
   pos=ClampPet(p,area);
   double before=pos.X-area.Left,after=area.Right-pos.X-108;
   leftSide=before>=300||before>=after;
   sprite.RenderTransform=leftSide?Transform.Identity:flip;
   double room=Math.Min(300,leftSide?before:after);
   bubble.MaxWidth=room;
   bool expanded=bubble.Visibility==Visibility.Visible;
   companion.Width=expanded?408:108;
   ((Canvas)companion.Content).Height=expanded?138:75;
   if(!expanded){
    companion.Left=pos.X;companion.Top=pos.Y;
    Canvas.SetLeft(sprite,0);Canvas.SetTop(sprite,0);
    return;
   }
   companion.Left=pos.X-(leftSide?room:0);
   companion.Top=Math.Max(area.Top,Math.Min(area.Bottom-138,pos.Y-31));
   Canvas.SetLeft(sprite,leftSide?room:0);
   Canvas.SetTop(sprite,pos.Y-companion.Top);
   if(bubble.IsVisible)align();
  };
  bubble.IsVisibleChanged+=delegate{move(pos);};
  move(pos);
  Point origin=new Point(),start=new Point();
  bool dragging=false;
  Func<Point> cursor=()=>PresentationSource.FromVisual(companion).CompositionTarget.TransformFromDevice.Transform(companion.PointToScreen(Mouse.GetPosition(companion)));
  petClicks=new PetClicks(()=>Run(true),EnterStudio);
  fox.MouseRightButtonUp+=(sender,e)=>{
   e.Handled=true;
   if(!fox.IsMouseCaptured)ToggleChat();
  };
  w.Closed+=delegate{petClicks.Cancel();};
  fox.MouseLeftButtonDown+=(sender,e)=>{
   petClicks.Down(e.ClickCount);
   origin=pos;start=cursor();dragging=false;fox.CaptureMouse();
  };
  fox.MouseMove+=delegate{
   if(!fox.IsMouseCaptured||Mouse.LeftButton!=MouseButtonState.Pressed)return;
   Vector delta=cursor()-start;
   if(!dragging&&!IsDrag(delta))return;
   dragging=true;move(origin+delta);
  };
  fox.MouseLeftButtonUp+=delegate{
   if(!fox.IsMouseCaptured)return;
   Vector delta=cursor()-start;
   fox.ReleaseMouseCapture();
   if(!dragging&&!IsDrag(delta)){petClicks.Up();return;}
   petClicks.Cancel();
   move(origin+delta);
   try{File.WriteAllText(path,pos.ToString(System.Globalization.CultureInfo.InvariantCulture));}
   catch(Exception){Bubble("Não consegui salvar minha posição.",50);}
  };
 }
 FrameworkElement panelRoot;
 bool panelPending;
 void LoadPanel(){
  if(panelRoot!=null)return;
  using(var stream=typeof(Fox).Assembly.GetManifestResourceStream("Panel.xaml"))
   panelRoot=(FrameworkElement)XamlReader.Load(stream);
  ((Border)w.FindName("panel")).Child=panelRoot;
  Assets(w);
  T("input").TextChanged+=delegate{Visible("hint",T("input").Text.Length==0);};
 }
 void EnsurePanel(){
  if(!panelPending)return;
  LoadPanel();
  panelPending=false;
  var area=SystemParameters.WorkArea;
  Get<ScrollViewer>("prefs").MaxHeight=Math.Max(100,Math.Min(455,area.Height-225));
  Get<ScrollViewer>("scroll").Height=Math.Max(85,Math.Min(246,area.Height-500));
  Get<PasswordBox>("key").PasswordChanged+=delegate{ResetModels();};
  B("fetch").Click+=delegate{Fetch();};B("refresh").Click+=delegate{Fetch(true);};
  B("all").Click+=delegate{
   bool check=Choices().Any(x=>x.IsChecked!=true);
   foreach(var x in Choices())x.IsChecked=check;
   UpdateChoices();
  };
  var combo=Get<ComboBox>("provider");combo.SelectedIndex=cfg.provider;
  combo.SelectionChanged+=delegate{
   int i=combo.SelectedIndex;
   T("url").Text=ProviderApi.servers[i];T("route").Clear();Get<ComboBox>("auth").SelectedIndex=0;ResetModels();
   T("model").Text=i==0?"gpt-4o-mini":"";
  };
  B("useNvidia").Click+=delegate{
   string key=Get<PasswordBox>("key").Password.Trim();
   combo.SelectedIndex=Array.IndexOf(ProviderApi.servers,ProviderApi.Nvidia);T("url").Text=ProviderApi.Nvidia;
   Get<PasswordBox>("key").Password=key;Fetch();
  };
  T("url").TextChanged+=delegate{Get<PasswordBox>("key").Clear();ResetModels();};
  T("route").TextChanged+=delegate{ResetModels();};
  Get<ComboBox>("auth").SelectionChanged+=delegate{ResetModels();};
  T("route").Text=cfg.route;Get<ComboBox>("auth").SelectedIndex=cfg.auth;
  T("voice").TextChanged+=delegate{Get<PasswordBox>("vkey").Clear();};
  T("url").Text=cfg.url;T("model").Text=cfg.model;T("voice").Text=cfg.voice;T("stt").Text=cfg.stt;T("style").Text=cfg.style;Get<CheckBox>("adapt").IsChecked=cfg.adapt;Get<TextBlock>("learned").Text=Agent.Preference(cfg);
  T("seconds").Text=cfg.seconds.ToString();T("font").Text=cfg.font.ToString();
  Get<PasswordBox>("key").Password=cfg.key;Get<PasswordBox>("vkey").Password=cfg.vkey;
  SetupAgent();ResetModels();Get<CheckBox>("mic").IsChecked=cfg.mic;Get<CheckBox>("show").IsChecked=cfg.show;
  Switcher();
  // The provider editor builds its model checkboxes only when expanded.
  Get<ComboBox>("active").SelectionChanged+=delegate{
   string id=Get<ComboBox>("active").SelectedItem as string;
   if(id==null||id==cfg.model)return;
   string prev=cfg.model;cfg.model=id;
   try{LocalStore.Persist(cfg);T("model").Text=id;Status("Modelo ativo • "+id);}
   catch(Exception e){cfg.model=prev;Get<ComboBox>("active").SelectedItem=prev;Status(e.Message);}
  };
  Tasks();Tab(false);OpenChat();Status(WindowsAgenda.Error??logError??(ready?"Pronta":"Escolha a IA e salve no fim da aba."));
  T("input").Text=savedInput;savedInput="";
  Visible("older",earlier>0);
  GuardSettings();
  B("save").Click+=delegate{Save();};
  B("newSmall").Click+=delegate{if(!busy&&!recording){ResetConversation();Tab(false);T("input").Focus();Status("Nova conversa");}};
  Lock(busy||recording);
  B("quit").Click+=delegate{w.Close();};
  B("send").Click+=delegate{Run(false);};
  T("input").KeyDown+=(o,e)=>{if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;Run(false);}};
 }
 void ToggleChat(){
  if(full||closing)return;
  if(petClicks!=null)petClicks.Cancel();
  var panel=Get<Border>("panel");
  if(panel.IsVisible){
   Visible("panel",false);w.Hide();ReleaseChatWhenHidden();return;
  }
  EnsurePanel();RestoreCards();Tab(false);Visible("panel",true);
  var area=SystemParameters.WorkArea;
  panel.Measure(new Size(w.Width,area.Height));
  double left=companion.Left-w.Width-8;
  if(left<area.Left)left=companion.Left+companion.ActualWidth+8;
  w.Left=Math.Max(area.Left,Math.Min(area.Right-w.Width,left));
  w.Top=Math.Max(area.Top,Math.Min(area.Bottom-panel.DesiredSize.Height,companion.Top+companion.ActualHeight-panel.DesiredSize.Height));
  w.Show();w.UpdateLayout();w.Top=Math.Max(area.Top,Math.Min(w.Top,area.Bottom-w.ActualHeight));w.Activate();Get<ScrollViewer>("scroll").ScrollToEnd();
  T("input").Focus();awake=tick+450;
 }
 bool renderVerified;
 void Start(bool check=false){
  using(var stream=typeof(Fox).Assembly.GetManifestResourceStream("Fox.xaml"))w=(Window)XamlReader.Load(stream);
  Directory.CreateDirectory(LocalStore.storage);
  string source=File.Exists(LocalStore.file)?LocalStore.file:LocalStore.legacy;
  if(File.Exists(source)){string saved=LocalStore.ReadSettings(source);
   cfg=json.Deserialize<Config>(saved);if(!saved.Contains("\"fiveSecondDefault\""))cfg.seconds=5;cfg.url=ProviderApi.ChatBase(cfg.url);if(!saved.Contains("\"localDefault\"")&&cfg.voice=="")cfg.mic=true;ready=!cfg.localOnly;}
  panelPending=true;
  SetupDismiss();StartAgenda();
  w.PreviewKeyDown+=(sender,e)=>{
   if(e.Key==Key.Escape&&!full){e.Handled=true;ToggleChat();}
  };
  var area=SystemParameters.WorkArea;
  w.Top=area.Top;w.Left=area.Left+(area.Width-w.Width)/2;
  w.MaxHeight=area.Height;w.UseLayoutRounding=true;w.SnapsToDevicePixels=true;w.Width=Math.Min(450,area.Width-12);w.Left=area.Left+(area.Width-w.Width)/2;
  var fox=Get<Canvas>("fox");

  var asleep=TimeSpan.FromMilliseconds(650);
  var watching=TimeSpan.FromMilliseconds(200);
  int napFrame=0;
  var timer=animationTimer=new DispatcherTimer{Interval=normal};

  fox.MouseEnter+=delegate{if(!timer.IsEnabled&&rise==0)ResumeFrames();};
  var panel=Get<Border>("panel");

  int previousFrame=tick;
  Art.Draw(fox,0,0,false);
  timer.Tick+=delegate{
   int previous=previousFrame;
   previousFrame=tick;

   bool active=ready&&(busy||recording||reading!=null||tick<awake||panel.IsVisible);
   if(previous/2!=tick/2)rise=Math.Max(0,Math.Min(4,rise+(active?1:-1)));
   bool idle=!active&&rise==0;
   var interval=idle?asleep:active&&rise==4&&!recording?watching:normal;
   if(timer.Interval!=interval){
    timer.Interval=interval;
    if(idle){napFrame=0;ReclaimAfterClose();}
   }
   var state=recording?PetState.Listening:busy?activity:reading!=null?(reading.kind=="project"?PetState.Work:PetState.Research):tick<reactionUntil?activity:PetState.Rest;
   Art.Draw(fox,idle?4+12*napFrame++:tick,rise,recording,state);
   // A short settling animation, then no scheduled redraws until an event.
   if(idle&&napFrame>=4)timer.Stop();
  };
  var pet=Get<Canvas>("pet");
  ((StackPanel)w.Content).Children.Remove(pet);
  companion=new Window{Title="Pipa • Fox",WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,Topmost=true,ShowInTaskbar=false,ShowActivated=false,Width=408,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,Content=pet,Left=area.Right-408};
  PositionPet(companion,fox,area);
  // Keep small transparent surfaces off the hardware compositor.
  foreach(var window in new[]{w,companion}){
   window.SourceInitialized+=delegate{
    var surface=(System.Windows.Interop.HwndSource)PresentationSource.FromVisual(window);
    surface.CompositionTarget.RenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
   };
  }
  ConnectStudio();
  companion.IsVisibleChanged+=delegate{if(companion.IsVisible)ResumeFrames();else timer.Stop();};
  w.Closed+=delegate{companion.Close();};
  bool started=false;
  w.ShowInTaskbar=false;
  w.Loaded+=delegate{
   if(started)return;
   started=true;w.Hide();companion.Show();OfferBrief();ScheduleWatch();
   if(WindowsAgenda.Active)PumpReports();
  };
  w.Closed+=delegate{if(researchCancel!=null)researchCancel.Cancel();};
  w.Closed+=delegate{if(watchTimer!=null)watchTimer.Stop();if(watchRequest!=null)watchRequest.Cancel();};
  companion.PreviewKeyDown+=(o,e)=>{if(e.SystemKey==Key.F4){e.Handled=true;w.Close();}};
  w.Closed+=delegate{if(recording)Recorder.Close();};
  if(check){
   EventHandler rendered=null;
   rendered=delegate{
    companion.ContentRendered-=rendered;
    w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{
     try{
      if(!companion.IsVisible||!fox.IsVisible||fox.ActualWidth<=0||w.IsVisible)return;
      ToggleChat();w.UpdateLayout();
      if(!panel.IsVisible||!T("input").IsVisible)return;
      ToggleChat();EnterStudio();studio.UpdateLayout();
      renderVerified=full&&studio.IsVisible&&Draft.IsVisible;
      LeaveStudio();
     }catch(Exception e){Console.Error.WriteLine(e);}
     finally{w.Close();}
    }));
   };
   companion.ContentRendered+=rendered;
  }
  new Application().Run(w);
 }
}
