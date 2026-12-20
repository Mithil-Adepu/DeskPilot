using DeskPilot;

static class Navigation
{
    sealed class Source(View page):IDesktop
    {
        public int Count;
        public Task<View> Inspect(CancellationToken token)=>Count==0?Task.FromResult(page):throw new TargetChanged("Changed");
        public Task Execute(Step step,CancellationToken token){ Count++; return Task.CompletedTask;}
        public Task<Decision> Review(Proposal[] p,CancellationToken token)=>Task.FromResult(new Decision(true));
    }
    sealed class Group:IPlanner
    {
        int count;
        public Task<Turn> Next(Job job,View view,List<string> history,CancellationToken token)=>Task.FromResult(++count switch{
            1=>new Turn([new("key","Switch",Text:"NextTab"),new("type","Obsolete",Text:"stale")]),
            2=>new Turn([new("set","Fresh",1,"new")]),
            _=>new Turn([new("done","Ready")])
        });
    }
    public static async Task Run()
    {
        var page=new View("Same",[new(1,"Edit","Title",true)],Browser:true);
        var first=new Source(page);
        var next=new Fake(page);
        var workspace=new Workspace([("Same",first)],_=>{}){Renew=(_,_)=>Task.FromResult(("Same",(IDesktop)next))};
        await Agent.Run(new("Navigate","",4,true),workspace,new Group(),_=>{},default);
        if(first.Count!=1 || next.Count!=1 || next.Approvals!=1)throw new Exception("Stale action or automatic permission crossed documents");
        try{await workspace.Inspect(default);Agent.RequiresApproval(new("key","tab",Text:"NextTab"),page with{Browser=false},false);throw new Exception("Native tab switch");}catch(InvalidDataException){}
        Console.WriteLine("Reviewed navigation, same-title group expiry and automatic permission reset passed");
    }
}
