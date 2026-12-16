namespace CaptainsKompasSchedule.Models;

public sealed record GroupChoice(string Course, string Group)
{
    public string Key => $"{Course}|{Group}";

    public string Display => $"{Course} · {Group}";
}
