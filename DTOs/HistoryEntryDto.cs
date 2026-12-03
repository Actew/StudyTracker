namespace StudyTracker.API.DTOs;

public sealed record HistoryEntryDto(int Id, string Subject, string Action, string Title, int? Minutes, DateTime CreatedAt);
