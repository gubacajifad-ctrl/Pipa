using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;

internal sealed class ModelUnavailable:Exception {
 internal ModelUnavailable(int code):base("Modelo temporariamente indisponível. HTTP "+code+"."){}
}
internal sealed class ModelUsage {
 internal int replies,missing,priced;
 internal long tokens;
 internal decimal usd;
 internal void Observe(object result){
  replies++;
  var data=result as Dictionary<string,object>;
  object raw;
  var usage=data!=null&&data.TryGetValue("usage",out raw)?raw as Dictionary<string,object>:null;
  long total;
  if(usage==null||!usage.TryGetValue("total_tokens",out raw)||!long.TryParse(Convert.ToString(raw,CultureInfo.InvariantCulture),out total)||total<0||total>int.MaxValue)missing++;
  else tokens+=total;
  decimal cost;
  if(usage!=null&&usage.TryGetValue("cost_usd",out raw)&&decimal.TryParse(Convert.ToString(raw,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out cost)&&cost>=0&&cost<1000000){priced++;usd+=cost;}
 }
 internal string Summary(){
  return replies+" respostas nesta sessão  •  "+(missing==replies?"tokens não informados":tokens.ToString("N0")+" tokens informados")+
    (missing>0?"\nSem contagem em "+missing+" resposta(s).":"")+
    (priced==0?"\nCusto em dólares não informado.":"\nCusto informado em "+priced+" resposta(s) • US$ "+usd.ToString("0.########"));
 }
}

partial class Fox {
 readonly Dictionary<string,ModelUsage> usage=new Dictionary<string,ModelUsage>();
 string lastModel="";
 async Task<dynamic> PostModel(string body,string model,CancellationToken token){
  string endpoint=cfg.url,key=cfg.key;
  int auth=cfg.auth;
  object response=await ProviderApi.Post(endpoint+"/chat/completions",key,new StringContent(body,Encoding.UTF8,"application/json"),auth,token);
  var label=new Uri(endpoint).Authority+"  /  "+model;
  if(!usage.ContainsKey(label))usage.Add(label,new ModelUsage());
  usage[label].Observe(response);lastModel=label;
  return response;
 }
 async Task<dynamic> TextRequest(object request,string model,CancellationToken token,object fastMessages){
  if(fastMessages!=null&&model=="nvidia/nemotron-3.5-super-vl-120b-a12b"&&new Uri(cfg.url).Host=="integrate.api.nvidia.com"){
   var options=new {model,messages=fastMessages,chat_template_kwargs=new {enable_thinking=false}};
   try{return await PostModel(json.Serialize(options),model,token);}
   catch(Exception ex){
    if(!ex.Message.StartsWith("Erro HTTP 400.")&&!ex.Message.StartsWith("Erro HTTP 422."))throw;
   }
  }
  return await PostModel(json.Serialize(request),model,token);
 }
 async Task<dynamic> ChatModel(string question,List<object> messages){
  bool plain=!Agent.Intent(question)&&cfg.mode!=1;
  string model=plain&&QuickQuestion(question)&&cfg.models.Contains(cfg.lightModel)&&cfg.lightModel!=""?cfg.lightModel:cfg.model;
  var fallback=cfg.reserveModel;
  try{return await TextRequest(Agent.Request(cfg,question,messages,model),model,CancellationToken.None,plain&&question.Length<=180&&cfg.mode==2?messages:null);}
  catch(ModelUnavailable){
   if(!plain||string.IsNullOrEmpty(fallback)||fallback==model||!cfg.models.Contains(fallback))throw;
  }
  Status("Tentando o modelo reserva…");
  return await PostModel(json.Serialize(Agent.Request(cfg,question,messages,fallback)),fallback,CancellationToken.None);
 }
 void ModelOptions(StackPanel panel){
  panel.Children.Add(Line("Roteamento do chat",true));
  panel.Children.Add(Line("Somente modelos deste provedor. A reserva recebe a mesma conversa uma vez em caso de limite ou indisponibilidade. Não vale para planejamento, visão ou ferramentas."));
  Func<string,string,ComboBox> select=(title,current)=>{
   panel.Children.Add(Line(title));
   var box=new ComboBox{Margin=new System.Windows.Thickness(0,0,0,8)};
   box.Items.Add("Desativado");
   foreach(var id in cfg.models.Distinct())box.Items.Add(id);
   box.SelectedIndex=Math.Max(0,box.Items.IndexOf(current));
   panel.Children.Add(box);return box;
  };
  var light=select("Perguntas simples",cfg.lightModel);
  var backup=select("Modelo reserva",cfg.reserveModel);
  panel.Children.Add(Link("Salvar roteamento",()=>{
   if(Change(()=>{cfg.lightModel=light.SelectedIndex>0?(string)light.SelectedItem:"";cfg.reserveModel=backup.SelectedIndex>0?(string)backup.SelectedItem:"";}))Go("models");
  }));
  panel.Children.Add(Line("Consumo da sessão",true));
  if(usage.Count==0)panel.Children.Add(Line("Nenhuma resposta de modelo nesta sessão."));
  foreach(var pair in usage)panel.Children.Add(Line(pair.Key+(lastModel==pair.Key?"  •  Último usado":"")+"\n"+pair.Value.Summary()));
 }
}
