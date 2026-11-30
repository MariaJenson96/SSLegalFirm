using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Models;

namespace CourtDiary.Core.Services;

public class NoteService
{
    public const int MaxLength = 10000;

    private readonly INoteRepository _notes;

    public NoteService(INoteRepository notes)
    {
        _notes = notes;
    }

    public Task<List<NoteSummary>> ListAsync(Guid userId, CancellationToken ct)
    {
        return _notes.ListAsync(userId, ct);
    }

    public Task<Note?> GetAsync(Guid userId, Guid noteId, CancellationToken ct)
    {
        return _notes.GetAsync(userId, noteId, ct);
    }

    // The text is saved exactly as typed.
    public Task<Guid> SaveAsync(Guid userId, Guid? noteId, string? body, byte[]? rowVersion, CancellationToken ct)
    {
        var error = Validate(body);
        if (error != null)
            throw new BusinessRuleException(BusinessRuleException.NoteLength, error);

        return _notes.SaveAsync(userId, noteId, body!, rowVersion, ct);
    }

    public Task DeleteAsync(Guid userId, Guid noteId, CancellationToken ct)
    {
        return _notes.DeleteAsync(userId, noteId, ct);
    }

    public static string? Validate(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return "Type something before saving.";
        if (body.Length > MaxLength)
            return "A note can be up to 10,000 characters.";
        return null;
    }
}
