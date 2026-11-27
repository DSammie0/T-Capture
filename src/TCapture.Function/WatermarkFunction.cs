using System.Net;
using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace TCapture.Function;

public sealed class WatermarkFunction
{
    [Function("watermark")]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "watermark")] HttpRequestData request,
        FunctionContext context)
    {
        var logger = context.GetLogger<WatermarkFunction>();

        try
        {
            using var document = await JsonDocument.ParseAsync(request.Body);
            var root = document.RootElement;
            if (!root.TryGetProperty("imageBase64", out var imageElement))
            {
                return await CreateResponse(request, HttpStatusCode.BadRequest, new { error = "imageBase64 is required." });
            }

            var base64 = imageElement.GetString();
            if (string.IsNullOrWhiteSpace(base64))
            {
                return await CreateResponse(request, HttpStatusCode.BadRequest, new { error = "imageBase64 cannot be empty." });
            }

            if (base64.Contains(','))
            {
                base64 = base64[(base64.IndexOf(',', StringComparison.Ordinal) + 1)..];
            }

            var imageBytes = Convert.FromBase64String(base64);
            using var source = Image.Load<Rgba32>(imageBytes);

            source.Mutate(ctx =>
            {
                var logoSize = Math.Max(40, (int)Math.Round(source.Width * 0.05));
                var padding = Math.Max(8, (int)Math.Round(source.Width * 0.012));
                using var logo = CreateLogo(logoSize);

                ctx.DrawImage(
                    logo,
                    new Point(source.Width - logoSize - padding, padding),
                    0.85f);
            });

            using var output = new MemoryStream();
            await source.SaveAsJpegAsync(output, new JpegEncoder { Quality = 92 });

            var result = new
            {
                imageBase64 = Convert.ToBase64String(output.ToArray()),
                contentType = "image/jpeg",
                width = source.Width,
                height = source.Height
            };

            return await CreateResponse(request, HttpStatusCode.OK, result);
        }
        catch (ImageFormatException ex)
        {
            logger.LogWarning(ex, "Invalid image format.");
            return await CreateResponse(request, HttpStatusCode.BadRequest, new { error = "Invalid image format." });
        }
        catch (FormatException ex)
        {
            logger.LogWarning(ex, "Invalid base64 image.");
            return await CreateResponse(request, HttpStatusCode.BadRequest, new { error = "Invalid image payload." });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Image watermarking failed.");
            return await CreateResponse(request, HttpStatusCode.InternalServerError, new { error = "Image processing failed." });
        }
    }

    private static Image<Rgba32> CreateLogo(int size)
    {
        var logo = new Image<Rgba32>(size, size);
        var white = new Rgba32(255, 255, 255, 216);
        var center = (size - 1) / 2f;
        var outerRadius = size * 0.45f;
        var borderWidth = Math.Max(3f, size * 0.04f);

        for (var y = 0; y < size; y++)
        {
            var top = size * 0.28f;
            var bottom = size * 0.78f;
            var barHeight = size * 0.11f;
            var barWidth = size * 0.13f;

            for (var x = 0; x < size; x++)
            {
                var distance = Math.Sqrt(Math.Pow(x - center, 2) + Math.Pow(y - center, 2));
                if (distance >= outerRadius - borderWidth && distance <= outerRadius)
                {
                    logo[x, y] = white;
                }

                var horizontal = x >= size * 0.25f && x <= size * 0.75f &&
                                  y >= top && y <= top + barHeight;
                var vertical = x >= (size - barWidth) / 2f && x <= (size + barWidth) / 2f &&
                               y >= top && y <= bottom;

                if (horizontal || vertical)
                {
                    logo[x, y] = white;
                }
            }
        }

        return logo;
    }

    private static async Task<HttpResponseData> CreateResponse(
        HttpRequestData request,
        HttpStatusCode status,
        object body)
    {
        var response = request.CreateResponse(status);
        response.Headers.Add("Content-Type", "application/json");
        await response.WriteStringAsync(JsonSerializer.Serialize(body));
        return response;
    }
}
