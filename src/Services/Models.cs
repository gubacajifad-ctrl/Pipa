using System.Collections.Generic;
using System.Linq;
public class Profile {
 public int provider,auth;
 public string url,key,model,route;
 public List<string> models;
 public static Profile From(Config c){return new Profile{provider=c.provider,auth=c.auth,url=c.url,key=c.key,model=c.model,route=c.route,models=c.models.ToList()};}
}
public class Config {
 public Addon bubbleModule=new Addon{name="Texto do balão",code=ModuleCode.Original};
 public List<Addon> addons=new List<Addon>();
 public List<Profile> profiles=new List<Profile>();
 public Dictionary<string,string> skills=new Dictionary<string,string>();
 public string mcpEndpoint="";
 public Dictionary<string,string> connections=new Dictionary<string,string>(),catalogs=new Dictionary<string,string>();
 public List<string> disabledSkills=new List<string>();
 public ComputerSettings computer=new ComputerSettings();
 public int auth;
 public int mode=2;
 public bool nativeTools=false,allowCreate=true,allowComplete=true,saveHistory=true,useMemory=false;
 public string memory="";
 public bool adapt=true;
 public int detailScore,exampleScore;
 public bool shareNotes;
 public string lightModel="",reserveModel="";
 public PageWatch watch=new PageWatch();
 public List<Research> reports=new List<Research>();
 public bool dailyBrief,quiet;
 public string silenceStart="",silenceEnd="";
 public string lastBrief="";
 public List<MemoryNote> notes=new List<MemoryNote>();
 public List<string> activity=new List<string>();
 public string route="";
 public int provider,seconds=5,font=15;
 public string url="https://api.openai.com/v1",model="gpt-4o-mini",key="",voice="",vkey="",stt="whisper-1",style="Responda em português, com simpatia e brevidade.";
 public bool fiveSecondDefault=true,mic=true,show=true,localDefault=true;
 public List<string> models=new List<string>();
 public bool agendaIds,localOnly,reminders=true,hideDone;
 public string defaultTime="";
 public List<Item> items=new List<Item>();
}
public class Item {
 public string id=System.Guid.NewGuid().ToString("N"),snooze="",snoozeDay="";
 public string title,date="",time="",category="Pessoal";
 public bool done,daily;
 public List<string> completed=new List<string>();
 internal Item Copy(){var copy=(Item)MemberwiseClone();copy.completed=new List<string>(completed);return copy;}
 internal bool On(string day){return date==""||date==day||daily&&string.CompareOrdinal(date,day)<=0;}
 internal bool Finished(string day){return daily?completed.Contains(day):done;}
 internal void SetDone(string day,bool value){
  if(!daily){done=value;return;}
  completed.Remove(day);
  if(value)completed.Add(day);
 }
}

