namespace FullTime.App.Shared.Services;

// Scoped, same lifetime as MatchUpdatesClient. Feeds the live-match badge on the Matches tab, which
// has to stay current on every page, not only while Matches.razor (and its own poll) is alive.
// SignalR pushes move the count as matches kick off and finish; the slow poll is only a fallback
// for a dropped connection or a missed push.
public class LiveMatchCountState(ApiClient api, MatchUpdatesClient matchUpdates, MatchLeaguePreferences prefs) : IDisposable
{
    // On the Web head this service lives per circuit, so the poll loop has to end with it.
    private readonly CancellationTokenSource _cts = new();
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(60);

    // Today's and yesterday's fixtures, by match ID: the badge counts InProgress among these. Kept
    // keyed by ID because a SignalR push carries no league ID, so it can only be applied to a match
    // whose league is already known to be visible.
    private readonly Dictionary<Guid, (long LeagueId, string Status)> _matches = [];
    private readonly Lock _lock = new();
    private bool _started;

    public int Count { get; private set; }

    public event Action? Changed;

    public async Task EnsureStartedAsync()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        var ct = _cts.Token;
        matchUpdates.MatchUpdated += OnMatchUpdated;
        prefs.Changed += Recount;

        try
        {
            // Matches.razor loads these on its own first visit; the app opens on Leagues, so
            // without this the badge would ignore the user's optional leagues until then.
            await prefs.InitializeAsync();
        }
        catch
        {
            // Falls back to the always-visible leagues until Matches loads the preferences.
        }

        try
        {
            await matchUpdates.EnsureStartedAsync();
        }
        catch
        {
            // The poll below still keeps the badge roughly right without the push connection.
        }

        _ = PollLoopAsync(ct);
    }

    private async Task PollLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await RefreshAsync();
            try
            {
                await Task.Delay(PollInterval, ct);
            }
            catch (TaskCanceledException)
            {
                break;
            }
        }
    }

    public void Dispose()
    {
        matchUpdates.MatchUpdated -= OnMatchUpdated;
        prefs.Changed -= Recount;
        _cts.Cancel();
        _cts.Dispose();
    }

    private async Task RefreshAsync()
    {
        try
        {
            // The API's date filter is a UTC day, so a late kickoff is still live after midnight
            // under yesterday's date.
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var days = await Task.WhenAll(
                api.GetUpcomingMatchesAsync(today.AddDays(-1)),
                api.GetUpcomingMatchesAsync(today));

            lock (_lock)
            {
                _matches.Clear();
                foreach (var m in days.SelectMany(d => d))
                {
                    _matches[m.Id] = (m.LeagueId, m.Status);
                }
            }

            Recount();
        }
        catch
        {
            // Network blips keep the last count rather than blanking the badge.
        }
    }

    private void OnMatchUpdated(MatchLiveUpdate update)
    {
        lock (_lock)
        {
            if (!_matches.TryGetValue(update.MatchId, out var existing))
            {
                return;
            }

            _matches[update.MatchId] = existing with { Status = update.Status };
        }

        Recount();
    }

    private void Recount()
    {
        int count;
        lock (_lock)
        {
            // Same visibility filter as Matches.razor, so the badge agrees with the live counts in
            // its competition list.
            count = _matches.Values.Count(m => m.Status == "InProgress" && prefs.IsVisible(m.LeagueId));
        }

        if (count != Count)
        {
            Count = count;
            Changed?.Invoke();
        }
    }
}
