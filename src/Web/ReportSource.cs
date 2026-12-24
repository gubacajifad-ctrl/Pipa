using System;
using System.Threading;
using System.Threading.Tasks;

internal abstract class ReportSource {
 internal static readonly ReportSource Web=new PublicPages();
 internal static readonly ReportSource Project=new LocalText();
 internal abstract bool Allowed(Config config,Research job);
 internal abstract Task<string> Read(string input,Research job,CancellationToken token);

 sealed class PublicPages:ReportSource {
  internal override bool Allowed(Config config,Research job){
   return config.computer.Permission("browse")==2&&job.root=="";
  }
  internal override async Task<string> Read(string input,Research job,CancellationToken token){
   if(!PageWatch.Valid(input))throw new ArgumentException();
   return (await LitePage.Fetch(input,token,true)).Text;
  }
 }
 sealed class LocalText:ReportSource {
  internal override bool Allowed(Config config,Research job){
   return config.computer.Permission("read")==2&&!string.IsNullOrEmpty(job.root)&&string.Equals(config.computer.folder,job.root,StringComparison.OrdinalIgnoreCase);
  }
  internal override Task<string> Read(string input,Research job,CancellationToken token){
   return Task.Run(()=>{
    token.ThrowIfCancellationRequested();
    if(input.IndexOf('|')>=0)throw new ArgumentException();
    var result=WorkspaceFiles.Run(job.root,"read",input);
    return result.Substring(result.IndexOf('\n')+1);
   },token);
  }
 }
}
