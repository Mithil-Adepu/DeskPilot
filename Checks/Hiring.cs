using DeskPilot;

static class Hiring
{
    // Recorded control roles from QA lab.txt. Use a separate positive case for a list exposing choices.
    const string Goal = """
        First name = Alex
        Email * = alex@example.invalid
        Phone = 0000000000
        Location = Bangalore
        Skill = JavaScript
        Remote = Yes
        Experience = Yes
        Why this role? = I build useful software.
        """;
    public static async Task Run()
    {
        var view = new View("Local", [
            new(15,"Edit","First name",true),new(17,"Edit","Email *",true),new(19,"Edit","Phone",true),
            new(21,"ComboBox","Location",false),new(23,"ComboBox","Skill",false),
            new(24,"RadioButton","Remote",false,"not selected"),new(26,"CheckBox","Experience",false,"Off"),
            new(36,"Edit","Why this role?",true)]);
        var form = new LocalForm();
        var job = new Job(Goal, "", 5, true);
        var rows = (await form.Next(job, view, [], default)).Steps;
        if (rows.Length != 4 || rows.Any(s => s.Action != "set")) throw new Exception("Expected four text inputs");
        foreach (var step in rows)
        {
            form.Record(step, FieldResult.Verified);
            var i = Array.FindIndex(view.Controls, c => c.Id == step.Id);
            view.Controls[i] = view.Controls[i] with { EmptyEditable = false, LocalValue = step.Text };
        }
        foreach (var (id, state) in new[] { (24, "selected"), (26, "On") })
        {
            var step = (await form.Next(job, view, [], default)).Steps.Single();
            if (step.Id != id || !Agent.RequiresApproval(step, view, true)) throw new Exception("Unreviewed choice");
            form.Record(step, FieldResult.Verified);
            var i = Array.FindIndex(view.Controls, c => c.Id == id);
            view.Controls[i] = view.Controls[i] with { State = state };
        }
        if ((await form.Next(job, view, [], default)).Steps.Single().Action != "help" || !form.Summary().Contains("8 requested · 6 completed · 2 unresolved"))
            throw new Exception("Unsupported choices were not reported");
        view.Controls[3] = view.Controls[3] with { State = "empty", Options = ["Bangalore", "Delhi"] };
        var choice = (await form.Next(job, view, [], default)).Steps.Single();
        if (choice.Id != 21 || !Agent.RequiresApproval(choice, view, true)) throw new Exception("Selection authorization");
        view.Controls[3] = view.Controls[3] with { Options = ["Bangalore", "Bangalore"] };
        if ((await form.Next(job, view, [], default)).Steps.Single().Action != "help") throw new Exception("Duplicate option");
        Console.WriteLine("QA hiring labels, reviewed controls, unsupported and duplicate selections passed");
    }
}
