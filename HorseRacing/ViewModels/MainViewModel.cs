using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using HorseRacing.Models;

namespace HorseRacing.ViewModels;

public partial class MainViewModel : BaseViewModel
{
    private readonly int[] _betSteps = [1, 2, 5, 10, 20, 50, 100, 200, 500, 1000, 5000];

    private int _seedMoney = 10;
    private int _totalPool = 0;
    private double _margin = 0.0;
    private int _finishPositionX = 600;

    private readonly Horse[] _horses = [
        new("Johnny", Color.FromRgb(155, 213, 20)),
        new("Lightning", Color.FromRgb(0, 50, 240)),
        new("Flower", Color.FromRgb(230, 20, 145)),
        new("Apollo", Color.FromRgb(255, 69, 0)),
        new("Midnight", Color.FromRgb(25, 25, 112)),
        new("Comet", Color.FromRgb(255, 215, 0)),
        new("Shadow", Color.FromRgb(105, 105, 105)),
        new("Spirit", Color.FromRgb(255, 255, 255)),
        new("Crimson", Color.FromRgb(220, 20, 60)),
        new("Hunter", Color.FromRgb(34, 139, 34)),
        new("Dakota", Color.FromRgb(139, 69, 19)),
        new("Phantom", Color.FromRgb(148, 0, 211)),
        new("Blizzard", Color.FromRgb(175, 238, 238)),
        new("Rusty", Color.FromRgb(210, 105, 30)),
        new("Nova", Color.FromRgb(255, 105, 180)),
        new("Zephyr", Color.FromRgb(47, 79, 79)),
        new("Pepper", Color.FromRgb(178, 34, 34)),
        new("Willow", Color.FromRgb(154, 205, 50)),
        new("Eclipse", Color.FromRgb(75, 0, 130)),
        new("Titan", Color.FromRgb(0, 128, 128))
    ];

    public int[] HorsesCountAvailable { get; } = [2, 3, 4, 5, 6];

    public int HorsesCount
    {
        get;
        set
        {
            field = value;
            PrepareNewRace(_oldBalance);
            OnPropertyChanged();
        }
    } = 4;

    private int _oldBalance = 100;

    [Range(0, int.MaxValue)]
    public int Balance
    {
        get;
        set
        {
            field = value;
            ValidateProperty(value);
            OnPropertyChanged();
            PlaceBetCommand.NotifyCanExecuteChanged();
        }
    }

    [Range(1, 10_000)]
    public int CurrentBet
    {
        get;
        set
        {
            field = value;
            ValidateProperty(value);
            OnPropertyChanged();
            PlaceBetCommand.NotifyCanExecuteChanged();
            IncreaseBetCommand.NotifyCanExecuteChanged();
            DecreaseBetCommand.NotifyCanExecuteChanged();
        }
    }

    public string? SelectedHorseName => SelectedHorseIndex is int index
        ? $"[{Participants[index].PositionAtStart}] {Participants[index].Horse.Name}"
        : null;

    public int? SelectedHorseIndex
    {
        get;
        set
        {
            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedHorseName));
        }
    }

    public ObservableCollection<RaceParticipant> Participants
    {
        get;
        set
        {
            field = value;
            OnPropertyChanged();
        }
    } = [];

    private int? NextBet
        => (_betSteps.FirstOrDefault(bet => bet > CurrentBet) is var next && next != 0)
        ? next
        : null;

    private int? PrevBet
        => (_betSteps.LastOrDefault(bet => bet < CurrentBet) is var prev && prev != 0)
        ? prev
        : null;

    private bool IsRaceStarted
    {
        get;
        set
        {
            field = value;
            OnPropertyChanged();
            StartCommand.NotifyCanExecuteChanged();
        }
    }

    public RelayCommand IncreaseBetCommand { get; }
    public RelayCommand DecreaseBetCommand { get; }
    public RelayCommand NextHorseCommand { get; }
    public RelayCommand PrevHorseCommand { get; }
    public RelayCommand PlaceBetCommand { get; }
    public RelayCommand StartCommand { get; }

    public MainViewModel()
    {
        IncreaseBetCommand = new(
            (_) => CurrentBet = (NextBet is int next) ? next : _betSteps.Last(),
            (_) => NextBet is not null
        );
        DecreaseBetCommand = new(
            (_) => CurrentBet = (PrevBet is int prev) ? prev : _betSteps.First(),
            (_) => PrevBet is not null
        );
        NextHorseCommand = new(
            (_) => SelectedHorseIndex = (SelectedHorseIndex + 1) % Participants.Count,
            (_) => Participants.Count > 1
        );
        PrevHorseCommand = new(
            (_) => SelectedHorseIndex = (SelectedHorseIndex - 1 < 0) ? Participants.Count - 1 : SelectedHorseIndex - 1,
            (_) => Participants.Count > 1
        );
        PlaceBetCommand = new(
            (_) =>
            {
                int horseIndex = SelectedHorseIndex ?? throw new UnreachableException("Horse not selected");

                _totalPool += CurrentBet;
                double horseBets = Participants[horseIndex].TotalBets += CurrentBet;
                Participants[horseIndex].UserBets += CurrentBet;
                Participants[horseIndex].BettingCoefficient = _totalPool * (1.0 - _margin) / horseBets;
                Balance -= CurrentBet;
            },
            (_) => Participants.Count != 0 && CurrentBet <= Balance
        );
        StartCommand = new(
            async (_) =>
            {
                int winner = await StartRaceAsync();
                PrepareNewRace(newBalance: GiveMeMoney(winner));
            },
            (_) => !IsRaceStarted
        );

        CurrentBet = 20;

        PrepareNewRace(100);

        SelectedHorseIndex = (Participants.Count > 0) ? 0 : null;
    }

    private int GiveMeMoney(int winner)
    {
        var horse = Participants[winner];
        var win = (int)(horse.UserBets * horse.BettingCoefficient);
        var newBalance = Balance + win;
        var ballanceDiff = newBalance - _oldBalance;

        if (Balance != _oldBalance)
        {
            if (horse.UserBets == 0)
            {
                // Poor guy.
                MessageBox.Show($"Oh no! You lost ${int.Abs(ballanceDiff)}.\n\nBalance: {newBalance}");
            }
            else
            {
                MessageBox.Show($"Congratulations! You win ${win}.\n\nBalance: {newBalance}");
            }
        }

        return newBalance;
    }

    private void PrepareNewRace(int newBalance)
    {
        const double LANE_SPACING = 50.0;

        // Pick random horses.
        Random.Shared.Shuffle(_horses);

        Participants.Clear();

        for (int i = 0; i < HorsesCount; i++)
        {
            Participants.Add(new RaceParticipant(_horses[i], i)
            {
                PositionX = 0,
                PositionY = 50 + (i * LANE_SPACING)
            });
        }

        Balance = newBalance;
        SelectedHorseIndex = 0;
    }

    private async Task<int> StartRaceAsync()
    {
        IsRaceStarted = true;

        bool isRaceFinished = false;
        int delayMS = 1000 / 24;
        int? winner = null;
        var stopwatch = Stopwatch.StartNew();

        while (!isRaceFinished)
        {
            await Task.WhenAll(
                Participants
                    .Select(p => p.AccelerateAsync())
                    .ToList()
            );

            isRaceFinished = true;

            var elapsed = stopwatch.Elapsed;

            for (int i = 0; i < Participants.Count; ++i)
            {
                var participant = Participants[i];

                if (participant.PositionX > _finishPositionX)
                {
                    participant.PositionX = _finishPositionX;
                    participant.Render();
                    winner ??= i;
                }
                else if (participant.PositionX < _finishPositionX)
                {
                    participant.Render();
                    isRaceFinished = false;
                    participant.RaceTime = elapsed;
                }
            }

            await Task.Delay(delayMS);
        }

        IsRaceStarted = false;
        stopwatch.Stop();

        return winner ?? throw new UnreachableException("No winner in race");
    }
}
