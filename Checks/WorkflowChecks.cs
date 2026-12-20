using DeskPilot;
static class WorkflowChecks
{
    public static async Task Run()
    {
        var stages=Workflow.Parse("Read => ready\nGo => next\nFinish => finished");
        var state=new View("doc",[new(1,"Text","Ready",false)]);
        var metrics=new RunMetrics();
        var result=await Workflow.Run(stages,new("job","",3,false),new Fake(state),()=>new Script(new Step("done","Finished")),metrics,_=>{},default);
        if(result.Completed!=1 || metrics.Turns!=1 || !result.Message.Contains("Unverified"))throw new Exception("Workflow trusted a model claim");
        var all=await Workflow.Run(stages,new("job","",3,false),new Fake(state with{Controls=[new(1,"Text","Ready Next Finished",false)]}),()=>new Script(),new(),_=>{},default);
        if(all.Completed!=3)throw new Exception("Workflow did not finish");
        try{Workflow.Parse("incomplete");throw new Exception("Missing proof");}catch(InvalidDataException){}
        Console.WriteLine("Stage parsing, visible evidence and false completion checks passed");
    }
}
