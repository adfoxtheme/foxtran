using System;
using System.Threading;
using System.Threading.Tasks;

// UIA providers belong to other processes and can stop responding. Serialize
// probes and cap the caller's wait so a bad provider cannot spawn an unbounded
// queue of worker threads or stall the Foxtran UI thread.
static class SelectionProbe {
 static readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
 const int BudgetMs=850;

 public static async Task<Selection> Run(Func<Selection> read){
  if(read==null)return null;
  if(!await gate.WaitAsync(BudgetMs))return null;
  var work=Task.Run(()=>{
   try{return read();}
   finally{gate.Release();}
  });
  if(await Task.WhenAny(work,Task.Delay(BudgetMs))!=work)return null;
  try{return await work;}catch{return null;}
 }

 public static async Task<bool> Check(Func<bool> read){
  if(read==null||!await gate.WaitAsync(BudgetMs))return false;
  var work=Task.Run(()=>{
   try{return read();}
   finally{gate.Release();}
  });
  if(await Task.WhenAny(work,Task.Delay(BudgetMs))!=work)return false;
  try{return await work;}catch{return false;}
 }
}
