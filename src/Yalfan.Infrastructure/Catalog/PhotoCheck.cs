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
    /// <summary>How many copies were made; throws when one is missing or the picture is refused.</summary>
    public static async Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        const int width = 1200;

        var files = services.GetRequiredService<IPhotoFiles>();
        using var plain = Image.Black(width, 1500, bands: 3).Cast(Enums.BandFormat.Uchar);
        var id = Guid.CreateVersion7();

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

            return copies.Count;
        }
        finally
        {
            files.Remove(id);
        }
    }
}
