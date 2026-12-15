# Monetization setup — AdMob ads + Remove Ads IAP

This documents the **manual, account-level steps** that can't be done from
code. The code side (packages, `IAPManager.cs`, `AdsManager.cs`, and the
game-over ad hook) is already implemented — see "How it works" at the
bottom. The main-menu purchase button is temporarily hidden for external
gameplay testing while the entitlement and restore paths remain intact.
Everything below must be done by a human with access to the AdMob, App Store
Connect, and Google Play Console accounts.

---

## 1. Create an AdMob account and app

1. Go to https://admob.google.com and sign in with the Google account that
   owns the app.
2. **Apps > Add app.** Create two AdMob "apps" — one for Android, one for
   iOS (same game, AdMob treats platforms separately). If the app isn't
   published yet, choose "No" when asked if it's listed on a store.
3. For each platform app, note the **App ID**. Format:
   `ca-app-pub-XXXXXXXXXXXXXXXX~YYYYYYYYYY`
4. Under each app, **Ad units > Add ad unit > Interstitial**. Create one
   interstitial ad unit per platform. Note the **Ad unit ID**. Format:
   `ca-app-pub-XXXXXXXXXXXXXXXX/ZZZZZZZZZZ`
5. Under each app, create one **Rewarded** ad unit shared by the game-over
   continue, double earnings, and extra chest. Note both ad unit IDs.

You'll end up with 6 IDs total: Android and iOS App IDs, two interstitial
ad unit IDs, and two rewarded ad unit IDs.

## 2. Enter the App ID in Unity

The Google Mobile Ads Unity Plugin needs the **App ID** (not the ad unit ID)
configured in `Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset`
before it will let you build — this is a separate, per-app identifier from
the ad unit IDs in step 3, and the plugin's build hook fails the build with
`[GoogleMobileAds] Android Google Mobile Ads app ID is empty` if it's blank.

This repo ships with **Google's sample App IDs** pre-filled so the project
builds out of the box during development:

```yaml
adMobAndroidAppId: ca-app-pub-3940256099942544~3347511713
adMobIOSAppId: ca-app-pub-3940256099942544~1458002511
```

These are the same well-known test publisher ID (`3940256099942544`) used
for the sample ad units in step 3 — safe to build and test with, never
associated with a real account. **Before submitting to either store**,
replace them with your real App IDs:

1. Open the project in Unity Editor.
2. Menu: **Assets > Google Mobile Ads > Settings**.
3. Paste the real Android App ID and iOS App ID (from step 1) into the
   matching fields, replacing the sample ones.
4. This overwrites `Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset`
   — commit that change.

## 3. Put the real ad unit IDs in code

Open `Assets/Scripts/AdsManager.cs` and replace the placeholder constants:

```csharp
private const string ProductionInterstitialIdAndroid = "ca-app-pub-REPLACE_WITH_YOUR_ID/REPLACE_WITH_YOUR_UNIT";
private const string ProductionInterstitialIdIOS = "ca-app-pub-REPLACE_WITH_YOUR_ID/REPLACE_WITH_YOUR_UNIT";
private const string ProductionRewardedIdAndroid = "ca-app-pub-REPLACE_WITH_YOUR_ID/REPLACE_WITH_YOUR_REWARDED_UNIT";
private const string ProductionRewardedIdIOS = "ca-app-pub-REPLACE_WITH_YOUR_ID/REPLACE_WITH_YOUR_REWARDED_UNIT";
```

with the matching real ad unit IDs from step 1. Leave the test ad unit IDs
alone — those are Google's official sample IDs, used automatically whenever
`Debug.isDebugBuild` is true (Editor and Development Builds), so you never
need to touch them and never risk accidental invalid-traffic flags on your
own account while developing. If a non-development build still contains a
missing or placeholder production ad-unit ID, `AdsManager` safely falls back
to the matching Google test unit and logs a warning. That prevents a broken
ad flow, but the fallback impressions earn no revenue.

## 4. Create the "Remove Ads" product in each store

The product ID **must be exactly** `remove_ads` in both stores — it must
match the `RemoveAdsProductId` constant in `Assets/Scripts/IAPManager.cs`.

**Google Play Console:**
1. **Monetize > Products > In-app products > Create product.**
2. Product ID: `remove_ads`. Type: this is a one-time purchase, so use a
   *managed product* (not a subscription).
3. Set price to ~$1.99 (nearest tier to $2 in most currencies).
4. Activate the product.
5. Play Console requires a merchant account with banking/tax details set up
   under **Setup > Payments profile** before real purchases can go through —
   do this once, it's easy to miss and blocks purchases silently otherwise.

**App Store Connect:**
1. **App > In-App Purchases > Manage > Create.**
2. Type: **Non-Consumable**.
3. Product ID: `remove_ads`. Reference name: anything internal (e.g. "Remove Ads").
4. Price tier: Tier 2 ($1.99 in the US, localized automatically elsewhere).
5. Fill in the required localized display name/description, then submit for
   review (IAPs are reviewed alongside your next app binary submission).
6. Agreements, Tax, and Banking must be completed in App Store Connect
   before sandbox/production purchases will work.

## 5. Let the packages resolve

On macOS, install CocoaPods with Homebrew rather than Apple’s system Ruby:

```bash
brew install cocoapods
pod --version
```

The bundled External Dependency Manager searches `/opt/homebrew/bin/pod`
directly, so Unity Hub does not need that directory in its inherited `PATH`.
Do not use `sudo gem install cocoapods` or `gem install --user-install` with
macOS Ruby 2.6; current CocoaPods dependencies require a newer Ruby runtime.

Reopen/focus the Unity Editor after `Packages/manifest.json` was updated
with `com.unity.purchasing` and `com.google.ads.mobile`. Watch for:

- Package Manager resolving the new packages plus their dependencies
  (`com.google.external-dependency-manager`, `com.unity.services.core`,
  etc.) — this can take a few minutes and may prompt Android resolver
  popups from EDM4U on first import.
- **Possible Unity Gaming Services project-linking prompt.** `com.unity.services.core`
  is a dependency of Unity IAP. If the Editor prompts you to link a Unity
  Cloud project, it's safe to do (free) — the classic IAP API used here
  doesn't depend on any cloud catalog/Remote Config feature, but the
  package may still want a project link for its own initialization.
- Check the **Console** window for compile errors. This code was written
  against Google Mobile Ads 11.4.0 and Unity IAP 5.4.2; treat any errors
  after package resolution as a setup problem that must be fixed before a
  device build.
- After an iOS build, open the generated `.xcworkspace` in Xcode rather than
  the `.xcodeproj`; CocoaPods dependencies are linked through the workspace.

## 6. Testing before you ship

- **One revival per run:** Lose all three lives in Normal/Rush and accept the
  rewarded offer. A completed ad restores three lives without resetting the
  score or waves. Lose all lives again: the run must end without another
  revival. Start a new run and confirm its continue offer is available.
- **Treasure chests** — Open the free chest with no ad ready. Check the
  wallet delta against the displayed prize. With a test ad ready, skip
  the extra chest ad, then retry and finish it. Only the completed ad
  should pay. Reload and verify that neither chest can pay again today.
- **Double earnings** — Finish a run with 1,250 points and decline any
  continue. Verify the wallet already increased by 1,250. With a test ad
  ready, choose Double Earnings and complete it. The wallet should increase
  by another 1,250 exactly once. The score should remain 1,250. Repeat
  after a revival and check that the bonus matches the whole run.
- **No bonus** — Skip or interrupt the test ad and verify the base payout
  remains intact. With no ad available or zero points, verify the offer
  stays hidden. Daily results must never enable a replay.
- **Decline/failure paths:** Declining ends the run. An unavailable, skipped,
  failed, or interrupted ad must not restore lives; retrying an unsuccessful
  ad is allowed while the first offer is open. Duplicate or late callbacks
  must not grant another revival. Daily and tutorial modes do not offer one.
- **Existing installs:** A legacy `Continues.Remaining` preference must have
  no effect. There is no free stored continue, balance, or refill flow.
- **Ads:** Development Builds use Google's test interstitial and rewarded
  ad unit IDs, so you'll see a "Test Ad" banner. In the Unity Editor, the
  rewarded completion is simulated and AdMob UI is bypassed to avoid the
  plugin's invisible placeholder pausing gameplay. Verify the real ad UI on
  Android and iOS Development Builds. Never tap your own production ads to
  test them; Google can permanently ban an AdMob account for invalid traffic.
- **Purchases (Android):** add your Google account as a **License Tester**
  under Play Console > **Setup > License testing**, then install via an
  Internal Testing track release — test purchases won't charge real money.
- **Purchases (iOS):** use a **Sandbox Tester** Apple ID (App Store Connect
  > Users and Access > Sandbox) signed into the device's App Store sandbox
  account, then run a Development build.
- Before IAP testing, re-enable `ShowRemoveAdsPurchaseButton` in
  `Assets/Scripts/UIManager.cs`. Verify that completing a test purchase
  disables the button, "Restore Purchases" in Settings recovers the flag on
  a fresh install, and no interstitial appears once ads are removed.

---

## How it works (code reference)

- `Assets/Scripts/IAPManager.cs` — Unity IAP wrapper. Non-consumable
  product `remove_ads`. Persists the purchase via `PlayerPrefs` so it
  survives without a network call once bought; `RestorePurchases()`
  reconciles it from the store on demand (App Store restore flow on iOS,
  automatic receipt re-validation elsewhere).
- `Assets/Scripts/AdsManager.cs` — owns separate preloaded interstitial and
  rewarded ads. `IAPManager.AdsRemoved` disables forced interstitials, while
  player-initiated rewards remain available.
- `Assets/Scripts/TreasureChests.cs` — the free and optional ad chest use
  the same odds and credit spendable points. Each is limited to one per
  UTC day. Receipts and wallet credits are stored locally together.
- `Assets/Scripts/UIManager.Earnings.cs` — offers one wallet bonus after
  game over in Campaign, Endless, or Daily. The offer waits for the continue
  decision and a ready ad. The level-clear screen is separate. The bonus
  never counts toward mastery, high scores, or Daily results.
- `Assets/Scripts/UIManager.cs` — contains the gated "Remove Ads - $2"
  main-menu button and a "Restore Purchases" row in Settings. The purchase
  button is disabled at the release-configuration level for the current
  gameplay test. The interstitial is shown when the player taps **Try Again**
  or **Main Menu** from the game-over screen (not at the instant of death, so
  the score reveal isn't interrupted), then the scene loads once the ad
  closes or fails to show. On the first Normal/Rush game over in a run, a
  one-time opt-in rewarded offer suspends the live round in place: falling
  objects, spawn and difficulty timers, power-up timers, and the current
  music position remain paused. Completing the ad resumes that exact state
  with three lives and three seconds of blinking invulnerability; no wave
  or level state is restarted. Lives are granted only after Google's reward
  callback and the full-screen ad closes. Declining finalizes game over and
  performs the normal object, power-up, and music cleanup.
- `Assets/Scripts/RoundManager.cs` — tracks the successful rewarded revival
  for the current run. The next death finalizes immediately. Starting a fresh
  run resets eligibility; no continue credits are saved between runs.
