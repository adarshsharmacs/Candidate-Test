namespace CandidateAI.Web.Models;

public class AnalysisResult
{
    public int FitScore { get; set; }
    public string Summary { get; set; } = "";
    public List<string> Pros { get; set; } = new();
    public List<string> Cons { get; set; } = new();
    public string Verdict { get; set; } = "";
}