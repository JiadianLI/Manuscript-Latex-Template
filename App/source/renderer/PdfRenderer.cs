using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace ManuscriptDesk
{
    internal static class PdfRenderer
    {
        // Dedicated process keeps native PDF objects out of the WPF dispatcher apartment.
        [MTAThread] static int Main(string[] args)
        {
            try { Render(args).GetAwaiter().GetResult(); return 0; }
            catch (Exception e)
            {
                byte[] message = Encoding.UTF8.GetBytes(e.Message);
                Console.OpenStandardError().Write(message, 0, message.Length);
                return 1;
            }
        }

        static async Task Render(string[] args)
        {
            if (args.Length != 3) throw new ArgumentException("Expected a PDF path, zero-based page and render width.");
            int index = Int32.Parse(args[1], CultureInfo.InvariantCulture);
            int width = Int32.Parse(args[2], CultureInfo.InvariantCulture);
            var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(args[0]));
            var document = await PdfDocument.LoadFromFileAsync(file);
            using (Stream output = Console.OpenStandardOutput())
            {
                if (index == -1)
                {
                    byte[] count = Encoding.ASCII.GetBytes(document.PageCount.ToString(CultureInfo.InvariantCulture));
                    output.Write(count, 0, count.Length);
                    return;
                }
                if (index < 0 || index >= document.PageCount || width < 64 || width > 4000)
                    throw new ArgumentOutOfRangeException("Invalid PDF page or width.");
                using (var page = document.GetPage((uint)index))
                using (var encoded = new InMemoryRandomAccessStream())
                {
                    await page.RenderToStreamAsync(encoded, new PdfPageRenderOptions { DestinationWidth = (uint)width });
                    encoded.Seek(0);
                    using (Stream bytes = encoded.AsStreamForRead()) bytes.CopyTo(output);
                }
            }
        }
    }
}
