# Status

Last update: 5 December 2026.

## Working

- Map with real tiles (OpenStreetMap / Mapbox), nearby memes as rarity dots, pinch and double-tap zoom.
- Hunt: claim a card, walk with the compass arrow, the meme appears as a 3D cube in AR, catch it.
- Three photos per catch (first by hand, the next two from new angles), sent in one request.
- Rewards from the server: coins, XP, rank, daily streak, XP boosters, streak freezes, leaderboard, collection.
- Meme library downloaded from the server (`GET /memes`) and cached on the phone, bundled memes as a fallback.
- Redesign after the Figma "Release" page: tab bar, map, hunt, profile, leaderboard, "Meme caught" sheet.
- Onboarding: welcome, nickname and year of birth, consent (notice from `GET /privacy-notice`), privacy text,
  permissions, "Location off" and "Camera off" screens.
- Android Back button on every screen.

## Not finished

- Boosts sheet still uses the old popup style.
- Onboarding and consent are hidden in the beta build.
- Not tested on a device yet: redesign, three photos, meme library, onboarding. iPhone not tested at all.

## Known issues

- A server meme without a valid PNG is skipped; if none load, the bundled memes are used.
- Leaving the AR screen while taking photos 2 and 3 loses the first photo (the hunt stays active).
- Auto-capture thresholds for photos 2 and 3 are first guesses and need tuning on devices.
- The privacy notice still has a placeholder for the data operator's name and contact.
