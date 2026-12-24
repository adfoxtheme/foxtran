use reqwest::{blocking::Client, redirect::Policy, Url};
use serde_json::{json, Value};
use std::{ffi::{c_char,CStr,CString}, time::Duration};

fn endpoint(base: &str) -> Result<Url,String> {
    let url = Url::parse(&format!("{}/chat/completions",base.trim_end_matches('/')))
        .map_err(|_|"Invalid API base URL")?;
    let local = matches!(url.host_str(),Some("localhost"|"127.0.0.1"|"[::1]"));
    if !(url.scheme()=="https" || (url.scheme()=="http" && local))
        || !url.username().is_empty() || url.password().is_some() || url.query().is_some()
        || url.fragment().is_some() {return Err("HTTPS required outside localhost".into())}
    Ok(url)
}

fn extract(data: &Value) -> Result<String,String> {
    data["choices"][0]["message"]["content"].as_str()
        .filter(|s| !s.trim().is_empty()).map(str::to_owned)
        .ok_or_else(||"Empty translation".into())
}

fn translate(input:&[u8])->Result<String,String>{
    let cfg:Value=serde_json::from_slice(input).map_err(|_|"Invalid request")?;
    let get=|key:&str| cfg[key].as_str().ok_or_else(||"Missing parameter".to_string());
    let url=endpoint(get("baseUrl")?)?;
    let client=Client::builder().timeout(Duration::from_secs(40)).redirect(Policy::none())
        .build().map_err(|_|"Cannot initialize HTTP")?;
    let mut req=client.post(url);
    let token=get("key")?;
    if !token.is_empty(){req=req.bearer_auth(token);}
    let body=json!({"model":get("model")?, "messages":[
        {"role":"system","content":get("instructions")?},
        {"role":"user","content":get("text")?}
    ]});
    let res=req.json(&body).send().map_err(|_|"Connection failed or timed out")?;
    if !res.status().is_success(){return Err(format!("HTTP {}",res.status().as_u16()))}
    extract(&res.json::<Value>().map_err(|_|"Invalid JSON response")?)
}

/// # Safety
/// Input must be a live NUL-terminated UTF-8 JSON buffer.
#[no_mangle]
pub unsafe extern "C" fn fox_translate(input:*const c_char)->*mut c_char {
    if input.is_null(){return std::ptr::null_mut()}
    let answer=std::panic::catch_unwind(||translate(CStr::from_ptr(input).to_bytes()));
    let value=match answer{
        Ok(Ok(s))=>json!({"result":s}),
        Ok(Err(e))=>json!({"error":e}),
        Err(_)=>json!({"error":"Internal error"}),
    };
    CString::new(value.to_string()).unwrap().into_raw()
}

/// # Safety
/// Pass a pointer returned by fox_translate exactly once.
#[no_mangle]
pub unsafe extern "C" fn fox_free(p:*mut c_char){
    if !p.is_null(){drop(CString::from_raw(p))}
}

#[cfg(test)]
mod tests{
    use super::*;
    #[test] fn restrict_transport(){
        assert!(endpoint("http://example.org").is_err());
        assert_eq!(endpoint("http://127.0.0.1:11434/v1/").unwrap().path(),"/v1/chat/completions");
    }
    #[test] fn parse_translation(){
        assert!(extract(&json!({})).is_err());
        assert_eq!(extract(&json!({"choices":[{"message":{"content":"Xin chào"}}]})).unwrap(),"Xin chào");
    }
}

