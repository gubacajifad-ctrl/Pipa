using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

internal static class ModuleCode {
 internal const string Original="function run(text) { return text; }";
 internal static string Parse(string raw){
  var code=(raw??"").Trim();
  if(code.StartsWith("```")&&code.EndsWith("```")&&code.IndexOf('\n')>=0)
   code=code.Substring(code.IndexOf('\n')+1).TrimEnd('`').Trim();
  if(!code.StartsWith("function run(",StringComparison.Ordinal)||code.Length>30000||
     code.Any(c=>char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format))
   throw new ArgumentException("A IA não retornou uma função run válida. Tente novamente.");
  return code;
 }
 internal static void Replace(Addon a,string before,string after){
  if(a.Remote||a.code!=before||a.permission==0||after==before)throw new InvalidOperationException("Módulo alterado, bloqueado ou sem mudanças. Reabra a lista.");
  var next=after==a.previous?after:Parse(after);
  a.previous=before;a.code=next;a.permission=1;
 }
 internal static async Task<string> BubbleText(Config c,string answer){
  var a=c.bubbleModule;
  if(a==null||a.Remote||a.permission!=2||c.mode!=2||a.code==Original||string.IsNullOrEmpty(answer)||answer.Length>8000)return answer;
  try{
   using(var timeout=new CancellationTokenSource(3500)){
    string result=await a.RunScript(answer,timeout.Token);
    if(a==c.bubbleModule&&a.permission==2&&c.mode==2&&!string.IsNullOrWhiteSpace(result))return result;
   }
  }catch(Exception){}
  return answer;
 }
}

partial class Fox {
 static TextBox ModuleField(StackPanel parent,string label,string text,bool readOnly=false){
  parent.Children.Add(Line(label));
  var field=new TextBox{Text=text,IsReadOnly=readOnly,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,
   MinHeight=55,MaxHeight=170,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxLength=2000};
  parent.Children.Add(field);return field;
 }
 internal async Task<string> GenerateModule(string before,string request){
    var messages=new[]{new {role="system",content="Edite a função JavaScript pura de texto. Retorne somente código começando por function run(text) { e devolva uma string. Sem Markdown, rede, arquivos, APIs de host ou bibliotecas."},new {role="user",content=json.Serialize(new {code=before,change=request})}};
    using(var timeout=new CancellationTokenSource(60000)){
     dynamic reply=await PostModel(json.Serialize(new {model=cfg.model,messages}),cfg.model,timeout.Token);
     return ModuleCode.Parse((string)reply["choices"][0]["message"]["content"]);
    }
 }
 void BubblePanel(StackPanel panel){
  var body=new StackPanel();
  Fold(panel,"code","Pipa  ·  Texto do balão",body);
  var a=cfg.bubbleModule;
  body.Children.Add(Line("Personalize como a resposta aparece na Fox. O chat mantém o original. Funciona no modo Agir."));
  bool active=a.permission==2;
  if(a.code!=ModuleCode.Original)body.Children.Add(ActionLink("checks",active?"Desativar no balão":"Ativar no balão",()=>{
   if(Change(()=>a.permission=active?1:2))Go("extensions");
  }));
  ModulePanel(body,a);
 }
 void ModulePanel(StackPanel parent,Addon a){
  var body=new StackPanel();Fold(parent,"code","Modificar com a Pipa",body);
  var before=a.code;
  ModuleField(body,"Código atual",before,true);
  var goal=ModuleField(body,"O que deve mudar?","");
  var sample=ModuleField(body,"Entrada de teste local","Olá! Como posso ajudar?");
  var expected=ModuleField(body,"Resultado esperado (opcional)","");
  var feedback=Line("A IA recebe o pedido e o código atual. O exemplo fica neste computador.");
  var preview=new StackPanel();
  Func<bool> valid=()=>cfg.mode==2&&a.permission>0&&a.code==before&&!a.Remote&&(a==cfg.bubbleModule||cfg.addons.Contains(a));
  if(!string.IsNullOrEmpty(a.previous)){
   ModuleField(body,"Versão anterior",a.previous,true);
   body.Children.Add(ActionLink("checks","Restaurar versão anterior",()=>{
    if(valid()&&Change(()=>ModuleCode.Replace(a,before,a.previous)))Go("extensions");
    else feedback.Text="Selecione Agir e confira a permissão do módulo.";
   }));
  }
  var generate=ActionLink("code","Gerar proposta",()=>{});
  generate.Click+=async delegate{
   preview.Children.Clear();
   if(!valid()||!ready||busy||recording||cfg.computer.Permission("summarize")==0){feedback.Text="Verifique Agir, o acesso ao módulo e a permissão de envio à IA.";return;}
   if(string.IsNullOrWhiteSpace(goal.Text)){feedback.Text="Descreva a alteração.";return;}
   generate.IsEnabled=false;
   try{
    if(MessageBox.Show("Enviar o código exibido e o pedido para "+new Uri(cfg.url).Host+"?","Pipa",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
    feedback.Text="Gerando proposta…";
    var sentGoal=goal.Text;
    string code=await GenerateModule(before,sentGoal);
    if(goal.Text!=sentGoal)throw new Exception("Pedido alterado. Gere novamente.");
    if(!valid()||code==before)throw new Exception("O módulo mudou ou a IA não propôs alterações.");
    ModuleField(preview,"Proposta para revisão",code,true);
    feedback.Text="Revise antes de executar o teste local.";
    var result=new StackPanel();
    var test=ActionLink("checks","Testar proposta",()=>{});
    test.Click+=async delegate{
     result.Children.Clear();test.IsEnabled=false;
     try{
      if(!valid()||goal.Text!=sentGoal)throw new Exception("Revise as permissões.");
      string input=sample.Text,want=expected.Text,request=goal.Text;
      string output=await new Addon{code=code}.RunScript(input,CancellationToken.None);
      ModuleField(result,"Resultado local",output,true);
      if(string.IsNullOrWhiteSpace(output)||want!=""&&want!=output)throw new Exception("Teste reprovado. A versão atual foi preservada.");
      feedback.Text="Teste concluído. Aplicar redefine a permissão do plugin para Perguntar ou desativa o balão personalizado até você ativá-lo.";
      result.Children.Add(ActionLink("checks","Aplicar código testado",()=>{
       if(!valid()||input!=sample.Text||want!=expected.Text||request!=goal.Text){feedback.Text="Dados alterados. Gere e teste novamente.";return;}
       if(Change(()=>ModuleCode.Replace(a,before,code)))Go("extensions");
      }));
     }catch(Exception e){feedback.Text=e.Message;}finally{test.IsEnabled=true;}
    };
    preview.Children.Add(test);preview.Children.Add(result);
   }catch(Exception e){feedback.Text=e.Message;}finally{generate.IsEnabled=true;}
  };
  body.Children.Add(generate);body.Children.Add(feedback);body.Children.Add(preview);
 }
}
