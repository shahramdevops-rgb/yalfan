using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Assistant;

namespace Yalfan.Application.Assistant;

/// <summary>
/// Deletes the questions older than <see cref="AssistantQuestion.KeptFor"/> (ADR 0092), run once a day by a worker in
/// Infrastructure. Deleted for good, since they are no record of the workshop's; the encrypted backups made meanwhile still
/// hold them, as they do everything deleted.
/// </summary>
public sealed class ForgetOldQuestions(IAppDbContext db, IClock clock)
{
    /// <summary>How many were forgotten: at most a day's or so, since it runs every day.</summary>
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var before = clock.UtcNow - AssistantQuestion.KeptFor;
        var old = await db.AssistantQuestions.Where(question => question.AskedAt < before).ToListAsync(cancellationToken);
        if (old.Count > 0)
        {
            db.AssistantQuestions.RemoveRange(old);
            await db.SaveChangesAsync(cancellationToken);
        }

        return old.Count;
    }
}
