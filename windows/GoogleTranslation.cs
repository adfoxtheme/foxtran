using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;

// The public web translator has no availability guarantee. Never forward AI credentials.
static class GoogleTranslation {
 sealed class CachedTranslation { public string Value; public DateTime Expires; }
 sealed class GoogleHttpException:Exception {
  public readonly int Code;
  public GoogleHttpException(int code):base("Google Translate HTTP "+code){Code=code;}
 }
 static readonly object CacheLock=new object(),EndpointLock=new object(),PaceLock=new object();
 static readonly Dictionary<string,CachedTranslation> Cache=new Dictionary<string,CachedTranslation>();
 static readonly DateTime[] Cooldown={DateTime.MinValue,DateTime.MinValue};
 static readonly int[] CooldownStatus={0,0};
 static int PreferredEndpoint;
 static DateTime LastRequest=DateTime.MinValue;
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
  return SendTo("translate.googleapis.com","gtx",text,language);
 }
 static string SendTo(string host,string client,string text,string language,bool get=false){
  string url="https://"+host+"/translate_a/single?client="+client+"&sl=auto&tl="+language+"&dt=t";
  if(get)url+="&q="+WebUtility.UrlEncode(text);
  var request=(HttpWebRequest)WebRequest.Create(url);
  request.Method=get?"GET":"POST";
  if(!get)request.ContentType="application/x-www-form-urlencoded; charset=UTF-8";
  request.AllowAutoRedirect=false;request.Timeout=request.ReadWriteTimeout=15000;
  request.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
  if(!get){
   var body=Encoding.UTF8.GetBytes("q="+WebUtility.UrlEncode(text));
   request.ContentLength=body.Length;
   using(var stream=request.GetRequestStream())stream.Write(body,0,body.Length);
  }
  using(var response=(HttpWebResponse)request.GetResponse())
  using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){
   if(response.StatusCode!=HttpStatusCode.OK)throw new InvalidDataException();
   return Parse(reader.ReadToEnd());
  }
 }
 static void Pace(){
  lock(PaceLock){
   int wait=350-(int)(DateTime.UtcNow-LastRequest).TotalMilliseconds;
   if(wait>0)Thread.Sleep(wait);
   LastRequest=DateTime.UtcNow;
  }
 }
 static string SendWithFallback(string text,string language){
  int first,second;DateTime now=DateTime.UtcNow;
  lock(EndpointLock){
   first=PreferredEndpoint;second=1-first;
   bool firstReady=Cooldown[first]<=now,secondReady=Cooldown[second]<=now;
   if(!firstReady&&!secondReady){
    int code=CooldownStatus.Contains(429)?429:CooldownStatus.Contains(403)?403:503;
    throw new GoogleHttpException(code);
   }
   if(!firstReady){int swap=first;first=second;second=swap;}
   if(!secondReady)second=-1;
  }
  int[] order=second<0?new[]{first}:new[]{first,second};
  Exception last=null;int lastHttp=0;
  foreach(int endpoint in order){
   Pace();
   try{
    string result=endpoint==0?SendTo("translate.googleapis.com","gtx",text,language):SendTo("clients5.google.com","dict-chrome-ex",text,language,true);
    lock(EndpointLock){PreferredEndpoint=endpoint;Cooldown[endpoint]=DateTime.MinValue;CooldownStatus[endpoint]=0;}
    return result;
   }catch(WebException ex){
    var response=ex.Response as HttpWebResponse;
    if(response==null){last=ex;lock(EndpointLock){Cooldown[endpoint]=DateTime.UtcNow.AddSeconds(5);CooldownStatus[endpoint]=503;}continue;}
    int code=(int)response.StatusCode;response.Dispose();lastHttp=code;last=ex;
    if(code!=403&&code!=429&&code<500)throw;
    lock(EndpointLock){Cooldown[endpoint]=DateTime.UtcNow.AddSeconds(code==429?45:code==403?120:8);CooldownStatus[endpoint]=code;}
   }catch(InvalidDataException ex){last=ex;lastHttp=0;lock(EndpointLock){Cooldown[endpoint]=DateTime.UtcNow.AddSeconds(8);CooldownStatus[endpoint]=0;}}
  }
  if(lastHttp==429||lastHttp==403)throw new GoogleHttpException(lastHttp);
  if(last!=null)throw last;
  throw new InvalidDataException();
 }
 public static string Translate(Config cfg,string text){
  try{
   string language=Language(cfg.Language),cacheKey=language+"\n"+text;DateTime now=DateTime.UtcNow;
   lock(CacheLock){
    CachedTranslation cached;
    if(Cache.TryGetValue(cacheKey,out cached)&&cached.Expires>now)return cached.Value;
    if(cached!=null)Cache.Remove(cacheKey);
   }
   string result=Run(text,language,SendWithFallback);
   lock(CacheLock){
    if(Cache.Count>=200){
     var expired=Cache.Where(item=>item.Value.Expires<=now).Select(item=>item.Key).ToArray();
     foreach(string key in expired)Cache.Remove(key);
     if(Cache.Count>=200)Cache.Remove(Cache.Keys.First());
    }
    Cache[cacheKey]=new CachedTranslation{Value=result,Expires=DateTime.UtcNow.AddMinutes(30)};
   }
   return result;
  }
  catch(GoogleHttpException ex){
   if(ex.Code==429)throw new Exception(cfg.T("Google Dịch đang giới hạn truy cập. Foxtran đã thử endpoint dự phòng; vui lòng đợi rồi thử lại.","Google Translate is rate-limiting requests. Foxtran tried a fallback endpoint; wait and try again."));
   if(ex.Code==403)throw new Exception(cfg.T("Google Translate từ chối các endpoint hiện có. Vui lòng thử lại sau.","Google Translate refused the available endpoints. Try again later."));
   throw new Exception(cfg.T("Google Dịch tạm thời không phản hồi. Vui lòng thử lại sau.","Google Translate is temporarily unavailable. Try again later."));
  }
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
