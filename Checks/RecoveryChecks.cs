using DeskPilot;
static class RecoveryChecks
{
    sealed class Surface:IDesktop
    {
        public int Reads,Reviews,Writes;
        public Task<View> Inspect(CancellationToken token)=>Task.FromResult(new View("Doc",[new(++Reads,"Button","Help",false)]));
        public Task<Decision> Review(Proposal[] p,CancellationToken token)=>++Reviews switch{
            1=>Task.FromResult(new Decision(false,Rescan:true)),
            2=>throw new StaleView("Shifted"),
            _=>Task.FromResult(new Decision(true))};
        public Task Execute(Step s,CancellationToken token){
            if(s.Id!=Reads)throw new Exception("Stale target");
            Writes++;return Task.CompletedTask;
        }
    }
    public static async Task Run()
    {
        var desk=new Surface();
        var plan=new Script(new Step("click","Help",1),new Step("click","Help",2),new Step("click","Help",3),new Step("done","Reviewed"));
        await Agent.Run(new("Help","",4,false),desk,plan,_=>{},default);
        if(desk.Writes!=1||desk.Reads!=4||desk.Reviews!=3)throw new Exception("Reinspection failed");
        Console.WriteLine("Explicit reinspection and pre-input recovery passed");
    }
}
