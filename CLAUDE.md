# FullTime — Project Conventions

Personal/family project (not TelXL work). Blazor/.NET MAUI football betting-with-friends app.
No real money changes hands — deliberately scoped away from UK Gambling Act concerns. Keep it
that way; don't add real-money payment flows.

## Architecture

- `FullTime.Api/` — ASP.NET Core Web API, EF Core + PostgreSQL, JWT auth.
- `FullTime.App.Shared/` — Razor Class Library holding ALL the actual UI (pages, components,
  layouts, services, `wwwroot/app.css`). Both `FullTime.App` (MAUI head) and `FullTime.App.Web`
  (Blazor Server web head) reference this and render the same markup. Put UI/business logic here,
  not in either head, unless it's genuinely platform-specific.
- `FullTime.Website/` — separate standalone marketing site, own `wwwroot`/`styles.css`, not
  related to `FullTime.App.Shared`. Don't assume changes to one affect the other.

**Per-host service pattern**: any capability that differs between MAUI and Web gets an interface
in `FullTime.App.Shared/Services/`, a `Maui*` implementation in `FullTime.App/Services/`, and a
`Web*` implementation in `FullTime.App.Web/Services/`, registered in `MauiProgram.cs` /
`Program.cs` respectively. Follow this pattern for any new platform-different capability rather
than branching on `DeviceInfo.Platform` inside shared code.

**Database name is `friendsacca`**, not "fulltime" — easy to guess wrong.

## Environment quirks (this dev machine)

- **Use the PowerShell tool, not Bash, for `adb` commands with `/sdcard/...` paths.** Git-bash's
  POSIX-to-Windows path translation mangles `/sdcard/...` arguments before they reach `adb`.
- When converting a screenshot's displayed coordinates to real device coordinates for
  `adb shell input tap`, multiply by `actual_width / displayed_width` — don't pass displayed
  coordinates straight through.
- If a MAUI Android build fails with a file-lock error (e.g. `XARLP7024`, "being used by another
  process"), run `dotnet build-server shutdown` first, then retry. If that's not enough, force
  clean `obj`/`bin` with PowerShell's `Remove-Item -Recurse -Force` — bash `rm -rf` sometimes can't
  fully clear MAUI's `obj/Debug/net10.0-android/lp/...` directories on Windows.
- Install a Debug Android build with `dotnet build -t:Install -f net10.0-android`, not
  `adb install` of the `-Signed.apk`. Debug uses Fast Deployment, so the APK has no assemblies and
  the app aborts on launch ("No assemblies found in .../.__override__").
- If the emulator can't resolve hostnames (the app says it can't reach FullTime, and
  `adb shell ping api.jtmtechnology.co.uk` gives "unknown host"), start it with
  `-dns-server 1.1.1.1,8.8.8.8`. It inherits the PC's internal TelXL DNS servers, which don't
  always answer.
- If Git Bash won't start (`fatal error - add_item ... errno 1`), run ssh/scp from PowerShell
  with Git's own client, `& "C:\Program Files\Git\usr\bin\ssh.exe"`. Windows OpenSSH rejects the
  key's permissions. A script piped from PowerShell into `bash -s` arrives with a BOM and CRLF
  line endings, so give it a throwaway first line and run it as `tr -d '\r' | tail -n +2 | bash -s`.
- MAUI's SDK has its own `Microsoft.Maui.Devices.IHapticFeedback`, which collides by name (via
  global usings) with any app-defined `IHapticFeedback` in the MAUI head. Fully qualify one of
  them at both the implementation and the DI-registration call site.
- No Mac is available in this environment. iOS-specific changes can't be built or tested locally —
  verify via Codemagic CI and the real device only.

## Testing conventions

- **Never manually set a real `Match` row's `Status`/scores to a fake "Finished" result to test
  settlement or celebrations.** The live sync will reset it back to `Upcoming` on its own schedule
  once it notices the match hasn't actually finished, and if the `Result` column isn't *also*
  cleared alongside `Status`/scores, it leaves the row in a state that crashes
  `SettlementService`'s sweep for *all* users, not just test ones. If a fake-settlement test is
  ever genuinely needed, use an isolated/local database instead of the production VM's.
- When creating throwaway test users/leagues/bets against the live API for a test, delete them
  again afterward, in FK-safe order: `BetLegPicks` → `BetLegs` → `Bets` → `LeagueMemberships` →
  `Leagues` → `Users`.
- Don't trust elapsed-time reasoning inferred from a sequence of screenshot tool calls (e.g. "I
  slept 500ms so X should have happened by now") — tool round-trip latency adds unpredictable real
  time on top of any explicit sleep, and this has produced wrong conclusions repeatedly. For
  reliable timing data, add temporary `Console.WriteLine`/logcat diagnostics with a `Stopwatch` and
  read real timestamps back out, then remove the diagnostics once done.
- Real AdMob ad unit IDs must never ship in a build submitted for a platform's **first-ever**
  review on that store — automated review bots interacting with real ad units before the app is
  approved/live risks invalid-traffic flags against the AdMob account. Only Google's published
  test IDs are safe for that first submission. Once a platform's app is approved and live, real
  IDs are correct going forward (including in later store-submitted builds for that platform) —
  don't revert to test IDs by default; check the app's actual current approval status per
  platform first. Android went live 2026-09-08 with real IDs
  (`ca-app-pub-8873351312647846~5927014987` app ID,
  `ca-app-pub-8873351312647846/9075922506` interstitial). iOS 1.0 was approved in December 2026
  and switched to real IDs from the next build (`ca-app-pub-8873351312647846~5712277040` app ID,
  `ca-app-pub-8873351312647846/8091028374` interstitial — AdMob's "Full Time ios" app, created
  back in August 2026). Both platforms are now past first approval, so real IDs on both are
  correct. Double-check `MauiInterstitialAdService.cs` and the `AndroidManifest.xml`/`Info.plist`
  AdMob app ID before any store submission.

## Deployment

Production runs on a single Oracle Cloud VM (`eu-paris-1`, `VM.Standard.A1.Flex`, Ubuntu 24.04
**ARM64**), public IP `89.168.59.239`, SSH as `ubuntu` with key `~/.ssh/oracle_fulltime`. The API is
served at `https://api.jtmtechnology.co.uk` via Cloudflare. It moved off GCP on 2026-09-21 — the
old `fulltime-vm` GCP box and `gcloud compute scp`/`ssh` commands are no longer the deploy target.

Standard pattern for pushing a new build (`X` = `api`, `website`, etc.; paths and service names
mirror the old GCP layout):
```
dotnet publish -c Release -r linux-arm64 --self-contained false -o publish-X
tar czf publish-X.tar.gz -C publish-X .
scp -i ~/.ssh/oracle_fulltime publish-X.tar.gz ubuntu@89.168.59.239:~/publish-X.tar.gz
ssh -i ~/.ssh/oracle_fulltime ubuntu@89.168.59.239 '
  sudo systemctl stop fulltime-X
  sudo rm -rf /opt/fulltime-X-previous
  sudo cp -r /opt/fulltime-X /opt/fulltime-X-previous
  sudo rm -rf /opt/fulltime-X/*
  sudo tar xzf ~/publish-X.tar.gz -C /opt/fulltime-X
  sudo chown -R fulltime:fulltime /opt/fulltime-X
  sudo systemctl start fulltime-X
'
```
- **Publish for `linux-arm64`, not `linux-x64`** — the box is Ampere ARM; an x64 build won't start.
- Verify with `sudo systemctl status fulltime-X`, and for the API,
  `curl https://api.jtmtechnology.co.uk/api/config` (expects `refreshIntervalSeconds` in the body).
- Clean up local `publish-X/` and `publish-X.tar.gz` afterward — don't commit them.
- **Opening a new port needs two changes**: the OCI security list rule *and* an OS-level
  `sudo iptables -I INPUT ... -j ACCEPT` followed by `sudo netfilter-persistent save`. Oracle's
  Ubuntu image REJECTs everything but SSH in `iptables` regardless of the security list.
- The VM hosts Postgres too, so org policy forbids Claude rebooting it — ask the owner.

For local Postgres access (a service already runs on this machine, distinct from the Oracle VM's DB):
don't try to guess or hunt for credentials — ask the user directly.

## Working conventions

- Comments explain non-obvious *why* (a constraint, a past incident, a workaround) — never *what*
  the code does, since well-named identifiers already cover that.
- Confirm with the user before pushing to the VM or writing to the production database, and before
  any other destructive/live action — don't assume standing approval from an earlier turn.
- Git: commit messages explain why, not what. Always end commits with
  `Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>`. Never `--amend`, never force-push.
