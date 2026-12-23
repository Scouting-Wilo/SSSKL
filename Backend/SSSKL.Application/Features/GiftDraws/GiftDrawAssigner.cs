using System.Security.Cryptography;

namespace SSSKL.Application.Features.GiftDraws;

/// <summary>Decides who draws whom.</summary>
public static class GiftDrawAssigner
{
    /// <summary>
    /// Puts the participants in a random circle and lets each one draw the next: nobody draws themselves, everyone
    /// is drawn exactly once, and no two people simply swap (unless there are only two).
    /// </summary>
    /// <param name="shuffle">Shuffles in place; a cryptographic shuffle by default, so the result can't be guessed.</param>
    public static IReadOnlyDictionary<string, string> Assign(IEnumerable<string> participantIds, Action<string[]>? shuffle = null)
    {
        var ids = participantIds.Distinct().ToArray();
        if (ids.Length < 2)
            throw new ArgumentException("Er zijn minstens twee deelnemers nodig.");

        (shuffle ?? (a => RandomNumberGenerator.Shuffle(a.AsSpan())))(ids);
        var result = new Dictionary<string, string>(ids.Length);
        for (var i = 0; i < ids.Length; i++)
        {
            result[ids[i]] = ids[(i + 1) % ids.Length];
        }
        return result;
    }
}
