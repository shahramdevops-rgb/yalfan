using Microsoft.Extensions.DependencyInjection;
using NetVips;
using Yalfan.Application.Catalog;
using Yalfan.Domain.Catalog;

namespace Yalfan.Infrastructure.Catalog;

/// <summary>
/// Makes one plain picture into a photo, finds every copy of it and removes it again: the proof that
/// where the API runs has libvips and a photos' folder it may write (ADR 0067). Without it, an image
/// missing either would be found by the operator, at the first photo.
/// </summary>
public static class PhotoCheck
{
    /// <summary>
    /// The photo made and how many copies it has; throws when one is missing or the picture is refused.
    /// With <paramref name="keep"/> it stays, with no row: the stack's check backs it up (ADR 0074), a
    /// photo the API made itself, its files with the modes they really get.
    /// </summary>
    public static async Task<PhotoCheckResult> RunAsync(IServiceProvider services, bool keep, CancellationToken cancellationToken)
    {
        const int width = 1200;

        var files = services.GetRequiredService<IPhotoFiles>();
        using var plain = Image.Black(width, 1500, bands: 3).Cast(Enums.BandFormat.Uchar);
        var id = Guid.CreateVersion7();
        var kept = false;

        try
        {
            var saved = await files.SaveAsync(id, plain.JpegsaveBuffer(), cancellationToken);
            if (saved.IsFailure)
            {
                throw new InvalidOperationException($"The check's own picture was refused: {saved.Error}.");
            }

            var copies = ProductPhoto.WidthsOf(width).SelectMany(step => Enum.GetValues<PhotoFormat>().Select(format => (step, format))).ToList();
            foreach (var (step, format) in copies)
            {
                if (files.Find(id, step, format) is null)
                {
                    throw new InvalidOperationException($"The copy {step} wide in {format} was not made.");
                }
            }

            kept = keep;
            return new PhotoCheckResult(id, copies.Count);
        }
        finally
        {
            if (!kept)
            {
                files.Remove(id);
            }
        }
    }
}

/// <summary>The photo <see cref="PhotoCheck"/> made, and how many copies of it.</summary>
public sealed record PhotoCheckResult(Guid Id, int Copies);
