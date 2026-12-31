using System;
using System.Text.RegularExpressions;

namespace PinTask {
  // Only the title is replaceable by the model. The original note remains a
  // verbatim suffix, even if the model omits, shortens or reformats it.
  internal static class OriginalContent {
    static readonly Regex Heading=new Regex(@"^ {0,3}(#{1,6})[ \t]+(?=\S)");
    static readonly Regex Fence=new Regex(@"^ {0,3}(\x60{3,}|~{3,})");
    internal static int Level(string line){
      return Heading.Match(line).Groups[1].Length;
    }
    static int HeadingFor(string note){
      int top=7,run=0;char marker=' ';
      foreach(string line in Regex.Split(note,@"\r\n?|\n")){
        var fence=Fence.Match(line);
        if(fence.Success){
          string span=fence.Groups[1].Value;
          if(run==0){run=span.Length;marker=span[0];}
          else if(span[0]==marker&&span.Length>=run&&line.Substring(fence.Length).Trim()=="")run=0;
          continue;
        }
        if(run!=0)continue;
        int level=Level(line);
        if(level>0)top=Math.Min(top,level);
      }
      return top==7?1:Math.Max(1,top-1);
    }
    internal static void Preserve(Todo item,string original){
      if(String.IsNullOrWhiteSpace(original))return;
      string body=item.Note;
      if(body==original||body.StartsWith(original+"\r\n",StringComparison.Ordinal)||
         body.StartsWith(original+"\n",StringComparison.Ordinal))return;
      bool plain=String.IsNullOrWhiteSpace(body);
      string prefix=plain?original:new string('#',HeadingFor(body))+" "+original;
      if(!plain&&(body==prefix||body.StartsWith(prefix+"\r\n",StringComparison.Ordinal)||
         body.StartsWith(prefix+"\n",StringComparison.Ordinal)))return;
      if(body.Length>0)prefix+="\r\n\r\n";
      item.Note=prefix+body;item.OriginalChars+=prefix.Length;
    }
  }
}
