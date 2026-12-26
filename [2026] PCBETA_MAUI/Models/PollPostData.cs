namespace PCBetaMAUI.Models;

public sealed class PollPostData
{
    public bool IsSingleBoxMode { get; init; }
    public IReadOnlyList<NewThreadPollOption> Options { get; init; } = Array.Empty<NewThreadPollOption>();
    public string OptionsText { get; init; } = string.Empty;
    public string MaxChoices { get; init; } = "1";
    public string Expiration { get; init; } = string.Empty;
    public bool VisibilityPoll { get; init; }
    public bool Overt { get; init; }
    public string Page { get; init; } = "1";
    public string DeleteAttachOp { get; init; } = "0";
    public string UploadAlbum { get; init; } = string.Empty;
    public string NewAlbum { get; init; } = string.Empty;
    public IReadOnlyList<string> UnusedAttachmentIds { get; init; } = Array.Empty<string>();
}
