using EQX.Core.Vision.Grabber;
using EQX.Vision.Grabber;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenCvSharp;
using System.IO;

namespace EQX.TemplateProject.Extensions;

public static class AddVisionDeviceExtension
{
    public static IHostBuilder AddVisionDevices(this IHostBuilder hostBuilder)
    {
        hostBuilder.ConfigureServices((_, services) =>
        {
#if SIMULATION
            services.AddSingleton<ICamera>(provider =>
            {
                var configuration = provider.GetRequiredService<IConfiguration>();
                string folder = configuration["Folders:SimulationImageFolder"]
                    ?? configuration["Folders:VisionDataFolder"]
                    ?? Path.Combine(AppContext.BaseDirectory, "SimulationImages");
                EnsureSimulationBmpExists(folder);
                var camera = new SimulationCamera(folder) { Name = "SimulationCamera" };
                camera.Connect();
                return camera;
            });
#endif
        });

        return hostBuilder;
    }

#if SIMULATION
    private static void EnsureSimulationBmpExists(string folder)
    {
        Directory.CreateDirectory(folder);
        if (Directory.EnumerateFiles(folder, "*.bmp").Any()) return;

        string[] otherImages = Directory.EnumerateFiles(folder)
            .Where(f => Path.GetExtension(f).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".tif" or ".tiff")
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (otherImages.Length > 0)
        {
            foreach (string src in otherImages)
            {
                using var gray = Cv2.ImDecode(File.ReadAllBytes(src), ImreadModes.Grayscale);
                if (gray.Empty()) continue;
                int alignedWidth = (gray.Width / 4) * 4;
                if (alignedWidth <= 0) continue;
                string dst = Path.Combine(folder, Path.GetFileNameWithoutExtension(src) + ".bmp");
                if (alignedWidth == gray.Width)
                {
                    Cv2.ImWrite(dst, gray);
                }
                else
                {
                    using var aligned = new Mat(gray, new Rect(0, 0, alignedWidth, gray.Height));
                    Cv2.ImWrite(dst, aligned);
                }
            }
            if (Directory.EnumerateFiles(folder, "*.bmp").Any()) return;
        }

        using var placeholder = new Mat(480, 640, MatType.CV_8UC1, Scalar.All(128));
        Cv2.ImWrite(Path.Combine(folder, "simulation_default.bmp"), placeholder);
    }
#endif
}
