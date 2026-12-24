using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
partial class Fox {
 List<MemoryNote> noteDraft;
 MemoryNote editingNote;
 string MemoryProject(){
  return activeChat!=null&&!string.IsNullOrWhiteSpace(activeChat.Project)?activeChat.Project:cfg.computer.folder??"";
 }
 void ListNotes(){
  string query=Recall.Fold(T("findNote").Text);
  var rows=Get<StackPanel>("notesList").Children;rows.Clear();
  foreach(var n in noteDraft.Where(x=>Recall.Fold(x.topic+" "+x.detail+" "+x.project).Contains(query))){
   var label=n.topic+"  ·  "+(n.project==""?"Geral":System.IO.Path.GetFileName(n.project));
   var button=Link(label,()=>EditNote(n));
   button.ToolTip=n.project==""?"Geral":n.project;
   rows.Add(button);
  }
  if(rows.Count==0)rows.Add(Line(query==""?"Nenhuma memória cadastrada.":"Nenhum resultado."));
 }
 void EditNote(MemoryNote n){
  editingNote=n;
  T("noteTopic").Text=n==null?"":n.topic;
  T("noteText").Text=n==null?"":n.detail;
  Get<CheckBox>("noteScoped").IsChecked=n!=null&&n.project!="";
  B("deleteNote").IsEnabled=n!=null;
  B("saveNote").Content=n==null?"Adicionar":"Atualizar";
  Get<TextBlock>("noteHint").Text=n!=null&&n.project!=""?"Projeto vinculado • "+n.project:"Salve as configurações para aplicar as alterações.";
 }
 void UpdateNote(bool delete){
  var hint=Get<TextBlock>("noteHint");
  try{
   var scoped=Get<CheckBox>("noteScoped").IsChecked==true;
   string project=editingNote!=null&&editingNote.project!=""?editingNote.project:MemoryProject();
   if(!delete&&scoped&&project=="")throw new Exception("Selecione um projeto antes de limitar a memória.");
   var note=delete?null:new MemoryNote{topic=T("noteTopic").Text.Trim(),detail=T("noteText").Text.Trim(),project=scoped?project:""};
   noteDraft=Recall.Change(noteDraft,editingNote,note);
   EditNote(null);ListNotes();
   hint.Text="Alteração pendente. Salve as configurações para confirmar.";
  }catch(Exception e){hint.Text=e.Message;}
 }
 void SetupNotes(){
  if(noteDraft!=null)return;
  noteDraft=cfg.notes.ToList();
  Get<CheckBox>("shareNotes").IsChecked=cfg.shareNotes;
  T("findNote").TextChanged+=delegate{ListNotes();};
  B("newNote").Click+=delegate{EditNote(null);};
  B("saveNote").Click+=delegate{UpdateNote(false);};
  B("deleteNote").Click+=delegate{if(editingNote!=null)UpdateNote(true);};
  ListNotes();
 }
}
