using Android.Graphics.Pdf;
using Android.OS;
using AGraphics = global::Android.Graphics;
using IOPath = System.IO.Path;

namespace OrientAnalyticApp.Platforms.Android;

public static class PdfPageRenderer
{
    public static List<string> RenderPdfPagesToPngs(string pdfPath, int targetWidthPx = 1200)
    {
        var outputPaths = new List<string>();
        if (string.IsNullOrWhiteSpace(pdfPath) || !File.Exists(pdfPath))
            return outputPaths;

        ParcelFileDescriptor? pfd = null;
        PdfRenderer? renderer = null;

        try
        {
            var javaFile = new Java.IO.File(pdfPath);
            pfd = ParcelFileDescriptor.Open(javaFile, ParcelFileMode.ReadOnly);
            if (pfd is null)
                return outputPaths;

            renderer = new PdfRenderer(pfd);
            string outputDir = IOPath.Combine(FileSystem.CacheDirectory, "PdfPages");
            Directory.CreateDirectory(outputDir);

            string baseName = IOPath.GetFileNameWithoutExtension(pdfPath);

            for (int i = 0; i < renderer.PageCount; i++)
            {
                using PdfRenderer.Page? page = renderer.OpenPage(i);
                if (page is null)
                    continue;

                int width = Math.Max(1, targetWidthPx);
                float scale = (float)width / Math.Max(1, page.Width);
                int height = Math.Max(1, (int)(page.Height * scale));

                using AGraphics.Bitmap? bitmap = AGraphics.Bitmap.CreateBitmap(width, height, AGraphics.Bitmap.Config.Argb8888!);
                if (bitmap is null)
                    continue;

                bitmap.EraseColor(AGraphics.Color.White);
                page.Render(bitmap, null, null, PdfRenderMode.ForDisplay);

                string pageFile = IOPath.Combine(outputDir, $"{baseName}_page_{i + 1}.png");
                using var stream = new FileStream(pageFile, FileMode.Create, FileAccess.Write);
                bitmap.Compress(AGraphics.Bitmap.CompressFormat.Png, 95, stream);
                stream.Flush();

                outputPaths.Add(pageFile);
            }
        }
        finally
        {
            renderer?.Close();
            pfd?.Close();
        }

        return outputPaths;
    }
}