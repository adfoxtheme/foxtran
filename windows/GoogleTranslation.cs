using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Text.RegularExpressions;

// The public web translator has no availability guarantee. Never forward AI credentials.
static class GoogleTranslation {
 static readonly Dictionary<string,string> Codes=new Dictionary<string,string>{
  {"vn","vi"},{"gb","en"},{"th","th"},{"cn","zh-CN"},{"tw","zh-TW"},{"jp","ja"},{"kr","ko"},
  {"fr","fr"},{"de","de"},{"es","es"},{"ru","ru"},{"pt","pt"},{"it","it"},{"id","id"},
  {"ae","ar"},{"bd","bn"},{"la","lo"},{"kh","km"},{"mm","my"},{"my","ms"},{"ph","tl"},
  {"tr","tr"},{"nl","nl"},{"pl","pl"},{"ua","uk"},{"se","sv"},{"no","no"},{"dk","da"},{"fi","fi"},
  {"is","is"},{"cz","cs"},{"sk","sk"},{"hu","hu"},{"ro","ro"},{"bg","bg"},{"gr","el"},{"ie","ga"},
  {"ee","et"},{"lv","lv"},{"lt","lt"},{"ge","ka"},{"am","hy"},{"az","az"},{"il","iw"},{"pk","ur"},
  {"ir","fa"},{"uz","uz"},{"mn","mn"},{"ke","sw"},
  {"Hindi","hi"},{"Tamil","ta"},{"Telugu","te"},{"Marathi","mr"},{"Gujarati","gu"},{"Kannada","kn"},
  {"Malayalam","ml"},{"Punjabi","pa"},{"Odia","or"},{"Hausa","ha"},{"Yoruba","yo"},{"Igbo","ig"}
 };
 public static string Language(string target){
  var entry=LanguageChoice.All.FirstOrDefault(x=>x.Target==target);
  string code;
  if(entry==null||(!Codes.TryGetValue(target,out code)&&!Codes.TryGetValue(entry.Code,out code)))
   throw new ArgumentException("Unsupported target language");
  return code;
 }
 public static string Parse(string json){
  var root=new JavaScriptSerializer().DeserializeObject(json) as object[];
  var rows=root!=null&&root.Length>0?root[0] as object[]:null;
  var result=new StringBuilder();
  if(rows!=null)foreach(var raw in rows){
   var fields=raw as object[];
   if(fields==null||fields.Length==0||!(fields[0] is string))throw new InvalidDataException();
   result.Append((string)fields[0]);
  }
  if(String.IsNullOrWhiteSpace(result.ToString()))throw new InvalidDataException();
  return result.ToString();
 }
 static string Send(string text,string language){
  var request=(HttpWebRequest)WebRequest.Create("https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl="+language+"&dt=t");
  request.Method="POST";request.ContentType="application/x-www-form-urlencoded; charset=UTF-8";
  request.AllowAutoRedirect=false;request.Timeout=request.ReadWriteTimeout=15000;
  request.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
  var body=Encoding.UTF8.GetBytes("q="+WebUtility.UrlEncode(text));
  request.ContentLength=body.Length;
  using(var stream=request.GetRequestStream())stream.Write(body,0,body.Length);
  using(var response=(HttpWebResponse)request.GetResponse())
  using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){
   if(response.StatusCode!=HttpStatusCode.OK)throw new InvalidDataException();
   return Parse(reader.ReadToEnd());
  }
 }
 public static string Translate(Config cfg,string text){
  try{return Run(text,Language(cfg.Language),Send);}
  catch(WebException ex){
   var res=ex.Response as HttpWebResponse;
   if(res==null)throw;
   int code=(int)res.StatusCode;res.Dispose();
   if(code==429)throw new Exception(cfg.T("Google Dịch đang giới hạn lượt dịch. Vui lòng thử lại sau.","Google Translate rate limit reached. Try again later."));
   throw new Exception("Google Translate · HTTP "+code);
  }catch(ArgumentException){throw new Exception(cfg.T("Kiểm tra ngôn ngữ đích hoặc phản hồi Google Dịch.","Check the target language or Google Translate response."));}
  catch(InvalidDataException){throw new Exception(cfg.T("Google Dịch không trả về bản dịch hợp lệ.","Google Translate returned an invalid translation."));}
 }
 // Preserve whitespace at chunk boundaries and return only complete translations.
 public static string Run(string text,string code,Func<string,string,string> send){
  var output=new StringBuilder();
  int pos=0;
  while(pos<text.Length){
   if(char.IsWhiteSpace(text[pos])){output.Append(text[pos++]);continue;}
   int end=Math.Min(text.Length,pos+4000);
   if(end<text.Length){
    int split=end;
    while(split>pos&&!char.IsWhiteSpace(text[split]))split--;
    if(split>pos+2000)end=split;
    else if(char.IsLowSurrogate(text[end]))end--;
   }
   while(end>pos&&char.IsWhiteSpace(text[end-1]))end--;
   var chunk=text.Substring(pos,end-pos);
   string value=send(chunk,code);
   if(String.IsNullOrWhiteSpace(value))throw new InvalidDataException();
   output.Append(value.Trim());pos=end;
  }
  return output.ToString();
 }
}
