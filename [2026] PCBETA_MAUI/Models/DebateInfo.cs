using System.Text.Json.Serialization;
using Microsoft.Maui.Controls;

namespace PCBetaMAUI.Models;

public class DebateInfo
{
    public string Winner { get; set; } = string.Empty;
    public string JudgmentTime { get; set; } = string.Empty;
    public string JudgeOpinion { get; set; } = string.Empty;
    public string BestDebater { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public string Judge { get; set; } = string.Empty;
    public DebateSideInfo Affirmative { get; set; } = new();
    public DebateSideInfo Negative { get; set; } = new();

    [JsonIgnore]
    public double AffirmativePercentage => GetPercentage(Affirmative.SupportCount, Negative.SupportCount);

    [JsonIgnore]
    public double NegativePercentage => GetPercentage(Negative.SupportCount, Affirmative.SupportCount);

    private static double GetPercentage(int count, int otherCount)
    {
        var total = count + otherCount;
        return total == 0 ? 0 : count * 100d / total;
    }
}

public class DebateSideInfo
{
    public int Stand { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SupportCount { get; set; }
    public string Opinion { get; set; } = string.Empty;
    public int DebaterCount { get; set; }
    public bool CanVote { get; set; }
    public List<DebateParticipant> Participants { get; set; } = new();
}

public class DebateParticipant
{
    public string UserId { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string AvatarUrl { get; set; } = string.Empty;

    [JsonIgnore]
    public ImageSource? AvatarSource { get; set; }
}
