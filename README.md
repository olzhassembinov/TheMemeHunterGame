# Meme Hunter (Unity client)

Location-based AR mobile game: players walk to places on a map, catch a meme card in AR and take three photos of
the place. Accepted photos help fill the accessibility map of Kazakhstan (doskaz.kz). This repository is the
Unity client; the backend is a separate FastAPI service (`https://api.zyangame.online`).

## Requirements

- Unity **6000.3.10f1** (Unity 6.3 LTS) with Android and iOS build support
- Packages (in `Packages/manifest.json`): URP, AR Foundation, ARCore / ARKit, XR Interaction Toolkit,
  Input System, TextMeshPro, Newtonsoft Json, NativeCamera

## Setup

1. Open the project in Unity Hub.
2. Map tiles: OpenStreetMap is used by default. For Mapbox, copy
   `Assets/Resources/.../MapboxConfiguration.txt.example` to `MapboxConfiguration.txt` in the same folder and put
   your Mapbox access token in it. `MapboxConfiguration.txt` is gitignored: never commit it.
3. Scenes: `WelcomeScreen` (start), `Profile` (map, cards, leaderboard, profile), `SampleScene` (AR hunt).

## Project layout

| Folder | What is there |
|---|---|
| `Assets/Scripts/Game` | Hunt logic, AR meme placement, GPS and compass, photo capture, progress, meme library |
| `Assets/Scripts/Net` | API client (`Api`), DTOs, session, `ApiConfig` (server URL and build flags) |
| `Assets/Scripts/UI` | Screens built from code after the Figma design: map, hunt HUD, profile, leaderboard, onboarding |
| `Assets/Scripts/UI/Kit` | Shared UI pieces: buttons, chips, icons, popups, layout helpers |
| `Assets/Resources` | Meme cards, icons, onboarding background, UI theme, materials loaded at runtime |
| `Assets/Editor` | Editor tools: UI preview captures, Android icon setup |

## Build flags

- `BETA_RELEASE` scripting define: beta build (name-only sign-up, no consent screens, dev tools hidden).
- `Features` class: switches for unfinished features (notifications, weekly league, meme price, donate).
- `ApiConfig.UseNativeCamera`: take photos with the phone camera app instead of the AR view.

## Building

- **Android:** Build Settings → Android → Build. Signing uses a local keystore that is not in the repository;
  do not commit keystore settings from `ProjectSettings.asset`. Icons: menu *Meme Hunter → Apply Android Icons*.
- **iOS:** Build Settings → iOS → Build, then open the Xcode project, sign with the team account and archive
  for TestFlight. iOS has no system Back button: every screen has its own close or back control.
