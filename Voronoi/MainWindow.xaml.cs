using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Voronoi;

public partial class MainWindow : Window
{
    private const int POINT_RADIUS = 2;
    private const int DPI = 96;

    private List<Site> _sites = [];
    private Random _rnd = new();
    private WriteableBitmap _bitmap;
    private int[] _pixels;
    private int _width = 750;
    private int _height = 650;

    public MainWindow()
    {
        InitializeComponent();

        _bitmap = new WriteableBitmap(_width, _height, DPI, DPI, PixelFormats.Bgr32, palette: null);
        _pixels = new int[_width * _height];

        DisplayImage.Source = _bitmap;
    }

    private void OnMouseLeftButtonDown(object? sender, MouseButtonEventArgs e)
    {
        var position = e.GetPosition(DisplayImage);
        AddSite((int)position.X, (int)position.Y);
        Compute();
    }

    private void OnMouseRightButtonDown(object? sender, MouseButtonEventArgs e)
    {
        if (_sites.Count == 0) return;
        var position = e.GetPosition(DisplayImage);
        var nearest = _sites
            .OrderBy(site => Distance(site.X, site.Y, (int)position.X, (int)position.Y))
            .First();
        _sites.Remove(nearest);
        Compute();
    }

    private void BtnGenerate_Click(object? sender, RoutedEventArgs e)
    {
        if (int.TryParse(TxtGenerateCount.Text, out int count))
        {
            for (int i = 0; i < count; i++)
            {
                AddSite(_rnd.Next(_width), _rnd.Next(_height));
            }
            Compute();
        }
        else
        {
            MessageBox.Show(
                $"Invalid input: {TxtGenerateCount.Text}",
                "Invalid vertices count",
                MessageBoxButton.OK,
                MessageBoxImage.Error
            );
        }
    }

    private void BtnClear_Click(object? sender, RoutedEventArgs e)
    {
        _sites.Clear();
        Array.Clear(_pixels, 0, _pixels.Length);
        UpdateBitmap();
        LblStats.Text = "Cleared";
    }

    private void BtnRemoveSmallest_Click(object? sender, RoutedEventArgs e)
    {
        if (_sites.Count == 0)
        {
            return;
        }

        if (double.TryParse(TxtRemovePercent.Text, out double percent))
        {
            int countToRemove = (int)Math.Ceiling(_sites.Count * (percent / 100.0));
            if (countToRemove >= _sites.Count)
            {
                countToRemove = _sites.Count - 1;
            }

            var toRemove = _sites.OrderBy(s => s.Area).Take(countToRemove).ToList();

            foreach (var site in toRemove)
            {
                _sites.Remove(site);
            }
            Compute();
        }
        else
        {
            MessageBox.Show(
                $"Invalid input: {TxtRemovePercent.Text}",
                "Invalid percentage",
                MessageBoxButton.OK,
                MessageBoxImage.Error
            );
        }
    }

    private void ComputeMode_Checked(object? sender, RoutedEventArgs e)
    {
        if (IsLoaded)
        {
            Compute();
        }
    }

    private void BtnForceCompute_Click(object sender, RoutedEventArgs e)
    {
        Compute();
    }

    private void AddSite(int x, int y)
    {
        int r = _rnd.Next(50, 255);
        int g = _rnd.Next(50, 255);
        int b = _rnd.Next(50, 255);
        int color = (r << 16) | (g << 8) | b;
        _sites.Add(new Site { X = x, Y = y, Color = color });
    }

    private void Reset()
    {
        foreach (var site in _sites)
        {
            site.Area = 0;
        }
    }

    private void Compute()
    {
        if (_sites.Count == 0)
        {
            return;
        }

        Reset();

        if (RbSingleThread.IsChecked == true)
        {
            RunMetrics("Single threaded", DoComputeSingleThreaded);
        }
        else
        {
            RunMetrics("Multi threaded", DoComputeMultiThreaded);
        }

        UpdateBitmap();
    }

    private void DoComputeSingleThreaded()
    {
        for (int y = 0; y < _height; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                int nearestIdx = FindNearestSiteIndex(x, y);
                _pixels[y * _width + x] = _sites[nearestIdx].Color;
                _sites[nearestIdx].Area++;
            }
        }
    }

    private void DoComputeMultiThreaded()
    {
        int numChunks = Environment.ProcessorCount;
        int chunkHeight = _height / numChunks;

        Parallel.For(0, numChunks, chunkIdx =>
        {
            int startY = chunkIdx * chunkHeight;
            int endY = (chunkIdx == numChunks - 1)
                ? _height
                : startY + chunkHeight;
            var areas = new int[_sites.Count];

            for (int y = startY; y < endY; y++)
            {
                for (int x = 0; x < _width; x++)
                {
                    int nearestSiteIndex = FindNearestSiteIndex(x, y);
                    _pixels[y * _width + x] = _sites[nearestSiteIndex].Color;
                    areas[nearestSiteIndex]++;
                }
            }

            for (int i = 0; i < _sites.Count; i++)
            {
                if (areas[i] > 0)
                {
                    Interlocked.Add(ref _sites[i].Area, areas[i]);
                }
            }
        });
    }

    private int FindNearestSiteIndex(int x, int y)
    {
        int minDistance = int.MaxValue;
        int nearestIndex = -1;

        for (int i = 0; i < _sites.Count; i++)
        {
            int distance = Distance(x, y, _sites[i].X, _sites[i].Y);
            if (distance < minDistance)
            {
                minDistance = distance;
                nearestIndex = i;
            }
        }
        return nearestIndex;
    }

    private void RunMetrics(string modeName, Action computeAction)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();

        var process = Process.GetCurrentProcess();
        var memBefore = process.WorkingSet64;
        var cpuBefore = process.TotalProcessorTime;
        var stopWatch = Stopwatch.StartNew();
        computeAction();
        stopWatch.Stop();
        var cpuAfter = process.TotalProcessorTime;
        var memAfter = process.WorkingSet64;
        var memDiff = long.Max(0, memAfter - memBefore);

        LblStats.Text =
            $"Threading mode: {modeName}\n" +
            $"Vertices: {_sites.Count}\n" +
            $"Time (real): {stopWatch.ElapsedMilliseconds} ms\n" +
            $"Time (CPU): {(cpuAfter - cpuBefore).TotalMilliseconds:F1} ms\n" +
            $"Memory used: {memDiff / 1024.0 / 1024.0:F3} MB";
    }

    private void UpdateBitmap()
    {
        _bitmap.WritePixels(new Int32Rect(0, 0, _width, _height), _pixels, _width * 4, 0);

        // Render sites.
        foreach (var site in _sites)
        {
            DrawPoint(site.X, site.Y, 0x000000);
        }
    }

    private void DrawPoint(int x, int y, int color)
    {
        // Point shape is "diamond".
        for (int dy = -POINT_RADIUS; dy <= POINT_RADIUS; ++dy)
        {
            for (int dx = -POINT_RADIUS; dx <= POINT_RADIUS; ++dx)
            {
                int nx = x + dx;
                int ny = y + dy;

                if (nx >= 0 && nx < _width && ny >= 0 && ny < _height)
                {
                    if (dx * dx + dy * dy <= POINT_RADIUS * POINT_RADIUS)
                    {
                        int[] dotPixel = [color];
                        _bitmap.WritePixels(new Int32Rect(nx, ny, 1, 1), dotPixel, 4, 0);
                    }
                }
            }
        }
    }

    private static int Distance(int x1, int y1, int x2, int y2)
    {
        int dx = x1 - x2;
        int dy = y1 - y2;
        return dx * dx + dy * dy;
    }
}
