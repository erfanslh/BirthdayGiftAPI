namespace BirthdayApp.DTO
{
    /// <summary>How a search result relates to the caller, so the frontend can show the right button.</summary>
    public enum UserRelationship
    {
        None,
        Friends,
        // The caller sent a request that is still pending (can undo).
        RequestSent,
        // The other user sent the caller a request that is still pending (can accept or reject).
        RequestReceived
    }
}
