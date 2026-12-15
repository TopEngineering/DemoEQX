using System.IO;
using System.Security.Cryptography;
using System.Text;
using EQX.Vision.Algorithms;
using Microsoft.Extensions.Configuration;
using OpenCvSharp;

namespace EQX.TemplateProject.Services
{
    public static class VisionImageFiles
    {
        private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
            { ".bmp", ".jpg", ".jpeg", ".png", ".tif", ".tiff" };

        public static Mat Read(string path)
        {
            var image = Cv2.ImDecode(File.ReadAllBytes(path), ImreadModes.Grayscale);
            if (!image.Empty()) return image;
            image.Dispose();
            throw new InvalidOperationException($"Could not read image '{path}'.");
        }

        public static string[] GetImages(string folder)
        {
            if (!Directory.Exists(folder)) throw new DirectoryNotFoundException($"Image folder does not exist: {folder}");
            var files = Directory.EnumerateFiles(folder)
                .Where(p => Extensions.Contains(Path.GetExtension(p)))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();
            if (files.Length == 0)
                throw new InvalidOperationException($"No images directly inside '{folder}'. Select the folder containing the image files.");
            return files;
        }
        public static string PrepareFile(string path)
        {
            path = Path.GetFullPath(path);
            if (!File.Exists(path)) throw new FileNotFoundException("Image file does not exist.", path);
            if (path.All(c => c < 128)) return path;
            string folder = CacheFolder(path);
            string target = Path.Combine(folder, "image" + Path.GetExtension(path).ToLowerInvariant());
            File.Copy(path, target, true);
            return target;
        }

        public static string PrepareFolder(string folder, string[]? files = null)
        {
            folder = Path.GetFullPath(folder);
            files ??= GetImages(folder);
            if (files.All(p => p.All(c => c < 128))) return folder;
            string target = CacheFolder(folder);
            var retained = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < files.Length; i++)
            {
                string path = Path.Combine(target, $"frame_{i:D8}{Path.GetExtension(files[i]).ToLowerInvariant()}");
                File.Copy(files[i], path, true);
                retained.Add(path);
            }
            foreach (string path in Directory.EnumerateFiles(target, "frame_*.*"))
                if (!retained.Contains(path)) File.Delete(path);
            return target;
        }

        public static void PrepareSource(GrabTool grab)
        {
            if (Convert.ToBoolean(grab.Parameters["IsUseCamera"])) return;
            if (Convert.ToBoolean(grab.Parameters["IsUseFolder"]))
                grab.Parameters["FolderPath"] = PrepareFolder(Convert.ToString(grab.Parameters["FolderPath"]) ?? "");
            else
                grab.Parameters["ImagePath"] = PrepareFile(Convert.ToString(grab.Parameters["ImagePath"]) ?? "");
        }

        public static string PrepareSimulationBmpFolder(string folder, string[]? files = null)
        {
            folder = Path.GetFullPath(folder);
            files ??= GetImages(folder);
            string target = CacheFolder("SimBmp:" + folder);
            var retained = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < files.Length; i++)
            {
                string dst = Path.Combine(target, $"frame_{i:D8}.bmp");
                retained.Add(dst);
                if (!File.Exists(dst) || File.GetLastWriteTimeUtc(dst) < File.GetLastWriteTimeUtc(files[i]))
                {
                    WriteGrayscaleBmp(files[i], dst);
                }
            }
            foreach (string existing in Directory.EnumerateFiles(target, "frame_*.bmp"))
                if (!retained.Contains(existing)) File.Delete(existing);
            return target;
        }

        public static string PrepareSimulationBmpFile(string path)
        {
            path = Path.GetFullPath(path);
            if (!File.Exists(path)) throw new FileNotFoundException("Image file does not exist.", path);
            string target = CacheFolder("SimBmpFile:" + path);
            string dst = Path.Combine(target, "image.bmp");
            if (!File.Exists(dst) || File.GetLastWriteTimeUtc(dst) < File.GetLastWriteTimeUtc(path))
            {
                WriteGrayscaleBmp(path, dst);
            }
            return target;
        }

        private static void WriteGrayscaleBmp(string sourcePath, string destinationPath)
        {
            using var gray = Read(sourcePath);
            int alignedWidth = (gray.Width / 4) * 4;
            if (alignedWidth <= 0) return;
            if (alignedWidth == gray.Width)
            {
                Cv2.ImWrite(destinationPath, gray);
            }
            else
            {
                using var aligned = new Mat(gray, new Rect(0, 0, alignedWidth, gray.Height));
                Cv2.ImWrite(destinationPath, aligned);
            }
        }

        private static string CacheFolder(string source)
        {
            string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source)));
            var configuration = App.AppHost?.Services.GetService(typeof(IConfiguration)) as IConfiguration;
            string root = configuration?["Folders:VisionDataFolder"] ?? Path.Combine(AppContext.BaseDirectory, "VisionImageCache");
            string folder = Path.Combine(root, "ImportedImages", key);
            Directory.CreateDirectory(folder);
            return folder;
        }
    }
}
