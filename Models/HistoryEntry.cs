namespace StudyTracker.API.Models;

public enum HistorySubject { Category, Study, Session }

public enum HistoryAction { Created, Updated, Completed, Archived, Restored, Deleted, Logged }

// One change made by a user. It keeps the name at the time, so it stays readable after the item is deleted.
public class HistoryEntry
{
    public int Id { get; set; }

    public HistorySubject Subject { get; set; }

    public HistoryAction Action { get; set; }

    public string Title { get; set; } = string.Empty;

    public int? Minutes { get; set; }

    public DateTime CreatedAt { get; set; }

    public int UserId { get; set; }

    public User User { get; set; } = null!;

    public static HistoryEntry Create(
        int userId, HistorySubject subject, HistoryAction action, string title, DateTime createdAt, int? minutes = null) =>
        new()
        {
            UserId = userId,
            Subject = subject,
            Action = action,
            Title = title,
            Minutes = minutes,
            CreatedAt = createdAt
        };
}
