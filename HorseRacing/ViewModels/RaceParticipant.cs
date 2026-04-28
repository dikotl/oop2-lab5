using System.Windows.Media;
using System.Windows.Media.Imaging;
using HorseRacing.Models;

namespace HorseRacing.ViewModels;

public class RaceParticipant : BaseViewModel
{
    private const double FRAME_RATE = 30.0;
    private const int FRAMES_COUNT = 12;

    private static readonly List<BitmapImage> _bodyFrames = new(capacity: FRAMES_COUNT);
    private static readonly List<BitmapImage> _colorMaskFrames = new(capacity: FRAMES_COUNT);

    public double _baseSpeed;
    private double _acceleration;

    public Horse Horse { get; init; }
    public SolidColorBrush Color { get; init; }
    public int PositionInRace { get; set { field = value; OnPropertyChanged(); } }
    public int PositionAtStart { get; set { field = value; OnPropertyChanged(); } }
    public int TotalBets { get; set { field = value; OnPropertyChanged(); } } = 0;
    public int UserBets { get; set { field = value; OnPropertyChanged(); } } = 0;
    public double BettingCoefficient { get; set { field = value; OnPropertyChanged(); } } = 1.0;

    public double PositionX { get; set { field = value; OnPropertyChanged(); } } = 10;
    public double PositionY { get; set { field = value; OnPropertyChanged(); } } = 10;
    public TimeSpan RaceTime { get; set { field = value; OnPropertyChanged(); } } = new();

    public int CurrentFrameIndex
    {
        get;
        set
        {
            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CurrentBodyFrame));
            OnPropertyChanged(nameof(CurrentColorMaskFrame));
        }
    }

    public BitmapImage? CurrentBodyFrame => (CurrentFrameIndex >= 0 && CurrentFrameIndex < _bodyFrames.Count)
        ? _bodyFrames[CurrentFrameIndex]
        : null;

    public BitmapImage? CurrentColorMaskFrame => (CurrentFrameIndex >= 0 && CurrentFrameIndex < _colorMaskFrames.Count)
        ? _colorMaskFrames[CurrentFrameIndex]
        : null;

    public RaceParticipant(Horse horse, int position)
    {
        _baseSpeed = Random.Shared.NextDouble() * (10.0 - 5.0) + 5.0;

        PositionInRace = position;
        PositionAtStart = position;
        Horse = horse;
        Color = new(horse.Color);

        LoadAnimationFrames();
    }

    private static void LoadAnimationFrames()
    {
        if (_bodyFrames.Count > 0) return;

        _bodyFrames.Clear();
        _colorMaskFrames.Clear();

        for (int frame = 0; frame < FRAMES_COUNT; ++frame)
        {
            string bodyPath = $"pack://application:,,,/Assets/Textures/Horse/horse_{frame:0000}.png";
            string maskPath = $"pack://application:,,,/Assets/Textures/HorseColorMask/horse_color_mask_{frame:0000}.png";

            _bodyFrames.Add(new BitmapImage(new Uri(bodyPath)));
            _colorMaskFrames.Add(new BitmapImage(new Uri(maskPath)));
        }
    }

    public Task AccelerateAsync()
    {
        return Task.Run(() =>
        {
            double multiplier = Random.Shared.NextDouble() * (1.0 - 0.7) + 0.7;
            _acceleration = _baseSpeed * multiplier;
        });
    }

    public void Render()
    {
        PositionX += _acceleration;
        CurrentFrameIndex = (CurrentFrameIndex + 1) % FRAMES_COUNT;
    }
}
