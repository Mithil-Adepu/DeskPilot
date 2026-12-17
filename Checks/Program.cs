using DeskPilot;
var v=new View("Notes",[new Control(1,"Edit","Name",true),new Control(2,"Button","Save",false)]);
void Check(bool ok){if(!ok)throw new Exception("Check failed");}
Check(!Agent.RequiresApproval(new("set","fill",1,"Test"),v,true));
Check(Agent.RequiresApproval(new("set","fill",1,"Test"),v,false));
Check(Agent.RequiresApproval(new("click","click",2),v,true));
foreach(var step in new Step[]{new("click","bad",99),new("shell","bad"),new("set","bad",2,"hi"),new("point","bad",X:5,Y:7),new("key","bad",Text:"Win")}){
 try{Agent.RequiresApproval(step,v,true);throw new Exception("Unexpected action");}catch(InvalidDataException){}
}
Console.WriteLine("Step validation and approval checks passed");
