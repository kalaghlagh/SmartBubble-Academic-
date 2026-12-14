using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.IO;
using Windows.Data.Pdf;
using Windows.Storage.Streams;
using SmartBubble.Documents;
using SmartBubble.Domain;

namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    static BitmapImage Decode(Stream stream)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.DecodePixelWidth = 900;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }
    async void Preview(Source source, ContentControl original, StackPanel thumbs)
    {
        string? path = null;
        try
        {
            var token = shutdown.Token;
            path = await vm.Copy(source, token);
            if (closing || vm.Page != Screen.Reformat && dialog == null) return;
            var open = Btn("Open copy|Ouvrir une copie|فتح نسخة", () => FileOperation(source));
            if (source.Extension == ".docx")
            {
                string text = await Task.Run(() => TextPreview.Read(path), token);
                original.Content = Frame(Scroll(T(text)), Hint("Text preview|Aperçu du texte|معاينة نصية"), open);
                return;
            }
            var large = new Image();
            var gallery = Stack();
            if (source.Extension == ".pdf")
            {
                using var file = File.OpenRead(path);
                using var input = file.AsRandomAccessStream();
                var pdf = await PdfDocument.LoadFromStreamAsync(input);
                for (uint i = 0; i < Math.Min(6u, pdf.PageCount); i++)
                {
                    if (closing || !original.IsLoaded || dialog == null && source != vm.Current) return;
                    using var page = pdf.GetPage(i);
                    using var output = new InMemoryRandomAccessStream();
                    await page.RenderToStreamAsync(output, new PdfPageRenderOptions
                    {
                        DestinationWidth = 900,
                        DestinationHeight = (uint)Math.Clamp(page.Size.Height / page.Size.Width * 900, 1, 2400)
                    });
                    output.Seek(0);
                    using var stream = output.AsStreamForRead();
                    var bitmap = Decode(stream);
                    if (i == 0) large.Source = bitmap;
                    var thumb = Btn($"{i + 1} / {pdf.PageCount}", () => large.Source = bitmap);
                    thumb.Content = Stack(new Image { Source = bitmap, Height = 90 }, Hint($"{i + 1} / {pdf.PageCount}"));
                    gallery.Children.Add(thumb);
                }
            }
            else
            {
                using var file = File.OpenRead(path);
                large.Source = Decode(file);
                gallery.Children.Add(new Image { Source = large.Source, Height = 100 });
            }
            thumbs.Children.Add(gallery);
            original.Content = Frame(large, bottom: open);
        }
        catch (OperationCanceledException) { }
        catch (Exception error)
        {
            App.Log(error);
            if (!closing) original.Content = Stack(Hint("Preview unavailable|Aperçu indisponible|المعاينة غير متاحة"), Btn(OpenLabel, () => FileOperation(source)));
        }
        finally
        {
            try { if (path != null) File.Delete(path); }
            catch (Exception error) { App.Log(error); }
        }
    }
}
