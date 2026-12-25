using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media.Imaging;
using QRCoder;

namespace StreamerTools;

public partial class MainWindow : Window
{
    private const int Port = 5123;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += async (_, _) => await StartAsync();
    }

    private async Task StartAsync()
    {
        try
        {
            var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            await WebServer.StartAsync(Port, key, new AudioService());

            var url = $"http://{LocalIp()}:{Port}/#{key}";
            Url.Text = url;
            Qr.Source = MakeQr(url);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"The server could not start: {ex.Message}", "Streamer Tools");
        }
    }

    private static string LocalIp()
    {
        try
        {
            // A UDP connect sends no data, it only picks the network adapter
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Connect("8.8.8.8", 53);
            return ((IPEndPoint)socket.LocalEndPoint!).Address.ToString();
        }
        catch (SocketException)
        {
            return "localhost";
        }
    }

    private static BitmapImage MakeQr(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(data).GetGraphic(10);

        var image = new BitmapImage();
        using var stream = new MemoryStream(png);
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        return image;
    }
}