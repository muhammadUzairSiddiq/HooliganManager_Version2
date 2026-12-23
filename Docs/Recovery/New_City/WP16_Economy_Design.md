# WP16 - Strategy-RTS Economy, Rewarded Ads and IAP (design, 22 Dec 2026)

Status: **v1, tune after playtest** - balance numbers and suggested prices approved by the producer (22 Dec) as the STARTING values; DESIGN + code in `Assets/Scripts/Economy`, `Shop`. Every number lives in `EconomyBalanceTable` / `DailyRewardTable` / `IapCatalog` (data, not code) so tuning needs no code change. Ad SDK decision (developer, 22 Dec): **AppLovin MAX via `AdsService`**.
Client rules respected (Docs/AI_SCOPE_GUARDRAILS.txt, Client_Messages_December_09 section 10):
rewarded ads only, opt-in, no forced/interstitial/banner ads, no ad after a match/mission/shift or during active play; no pay-to-win; basic RTS commands (move, guard, patrol), recovery, save/retry and "Rebuild At HQ" are never sold or ad-gated; ads/IAP grant only after SDK completion / confirmed delivery; no infinite cash button; Police and firm wallets stay separate; no offline or wall-clock income; existing saves keep every value.

## 1. Design pillars
1. **Cash is earned in the world.** Territory, businesses, matchdays, Away and missions pay the whole campaign. A player who never watches an ad or buys anything finishes the game (guardrail 13).
2. **Gems are a convenience wallet**, not progression. Sources: day-7 login, IAP. Sink: capped exchange into cash/supplies/intel, cosmetics. Nothing that wins fights is gem-only.
3. **Ads and IAP are shortcuts worth about 15-25 % of a normal play day**, never more. Hard daily caps make an ad farm impossible.
4. **Sinks scale with progress** (recruit cost, upgrade rank, heat) so the early cash never trivialises mid-game and late cash always has a use.

## 2. The four currencies (`Currency` enum in `EconomyService`; PlayerData fields)
| Currency | Field | Role | Earned by | Spent on |
|---|---|---|---|---|
| **Cash (£)** | `Money` | Main soft currency | businesses, matchday, Away, missions, login, ads | recruit packs (£1,200-5,000), training (£400 + 250 x rank), heal/recover (£750 pack or per-member), lay-low/bribe (heat), base and business upgrades (£250-350 per business, upgrades above), development projects |
| **Supplies** | `CitySupplies` | Operations stock | Away delivery (+3 per trip), matchday guard, daily day-3, ads (2), IAP pack | pub stocking ("USE 1 SUPPLY"), business restock, speed-ups of development projects |
| **Intel** | `CityIntel` | Information | scouting, daily day-5, ads (2), IAP pack | scout reports, rival reveal, raid early warning, tactic plans |
| **Gems** | `PremiumGems` | Premium convenience | day-7 login (20), IAP | exchange (capped 3/day), cosmetics, optional speed-ups |

Police mode keeps its own wallet (`PoliceCampaignData`); the firm economy below never pays into it and ads/IAP deliveries wait while Police is active (see 8).

## 3. Sources (per action, tunable)
| Source | Payout | Frequency / limit |
|---|---|---|
| Starting purse | £5,000 (existing, once per new campaign, never re-granted by migration) | once |
| Business income (burger 90, bakery 100, pizza 120 per simulation tick; x2 on matchday for pizza/pub) | £90-120 per tick | simulation ticks only; no offline accrual; income timer persisted (existing) |
| Matchday | raid repelled £150 (+2 rep, +3 morale); pub trading £200-260; barriers held up to £100 Away credit; Away fare credit £100-350 | per matchday, each objective once |
| Away | arrive £150, ambush beaten £100, end held £125 per push; +3 supplies per trip | per trip |
| Missions | M1 £4,000, M2 £5,200, M3 £6,800, M4 £8,500, M5 £12,000 | once per mission (existing) |
| Police shift pay | separate Police wallet, own table, not part of this file | hook only, never mixed |
| Daily login (7-day track) | section 5 | once per 24 h, claim button |
| Rewarded ads | section 4 | caps below |
| Gem exchange | 10 gems = £1,000 / 5 supplies / 5 intel | max 3 per day |
| Optional loot (guardrail: bounded, heat, cooldown) | £150-400, +heat | per cooldown (existing system) |

## 4. Rewarded-ad offers (all optional, player-initiated, from the Shop / HQ / a popup they opened)
Rule: reward is granted **only inside the SDK reward callback**, once per attempt, to the wallet that started it. Cancelled/failed/unready ads grant nothing and cost no cap. No offer is ever shown automatically after a match, mission or shift, and none is available during Police mode.

| Offer id | Reward (level 1) | Scales with campaign level | Cap / day | Cooldown | Note |
|---|---|---|---|---|---|
| `ad_cash` COLLECTION MONEY | £600 | x (1 + 0.20 x (level-1)) | 4 | 10 min | main offer |
| `ad_care` CARE FUND | £500 | same | 2 | 15 min | only offered when someone is injured; recovery itself is never gated |
| `ad_supplies` SUPPLY RUN | 2 supplies | none | 2 | 20 min | |
| `ad_intel` STREET INTEL | 2 intel | none | 2 | 20 min | |
| `ad_daily_double` DOUBLE TODAY'S LOGIN | +50 % of the claimed day's reward (cash/supplies/intel only, never gems) | by streak | 1 | after a claim | one per claimed day |

Global: max **8 ad rewards per rolling 24 h**, min **90 s** between any two, ads paused while the device clock is behind the last seen time.
Daily ceiling at level 1: 4 x 600 + 2 x 500 + 2 x 2 supplies/intel + double ~ **£3,500 + 4 supplies/intel**, about 25 % of a normal day. Level 5: about £5,900.
Legacy `GameAdRewards` (£200 supply grant, one per matchday) is kept untouched; recommend replacing it with `ad_cash` later (open item).

## 5. 7-day login track (one claim per 24 h, UTC, streak breaks after 48 h, existing clock-rewind guard)
| Day | Reward |
|---|---|
| 1 | £1,000 |
| 2 | £1,500 |
| 3 | £500 + 3 supplies |
| 4 | £2,000 |
| 5 | £500 + 3 intel |
| 6 | £3,000 |
| 7 | £3,000 + 20 gems |
Loop: after day 7 the track restarts, each completed week adds +10 % cash (max +50 %). A missed day (more than 48 h) restarts at day 1 and loses the bonus. Total week 1: £11,500 + 20 gems + 3 supplies + 3 intel. The ad double is optional on top. Granted once per claim (token `daily:<claimNo>`).

## 6. Sinks
Recruit (£1,200-5,000, heat markup), train (£400 + 250/rank), heal (£750 / per member £0.35-1.15 x hire rate), lay-low and bribe (cash by heat band), business purchase and upgrade (£250-350 +), development projects (cash + supplies), speed-ups (supplies or gems), stocking and restock (supplies), scouting (intel), cosmetics (gems or IAP), gem exchange (gems). Never sold: move/guard/patrol, recovery, save/retry, Rebuild At HQ.

## 7. Flow: day 1 / day 7 / day 30 (typical player, ~25 min day 1, ~20 min per later day)
| | Day 1 | Day 7 (cumulative) | Day 30 (cumulative) |
|---|---|---|---|
| Missions done | M1 (£4,000) | M2-M3 (£16,000) | all 5 (£36,500) |
| Matchday + Away + business | ~£1,800 | ~£14,000 | ~£70,000 |
| Login | £1,000 | £11,500 + 20 gems | ~£52,000 + ~85 gems |
| **F2P total earned** | ~£11,800 (incl. £5,000 start: £6,800 new) | ~£46,500 | ~£160,000 |
| Typical spend | 3 recruits £7,500, 1 heal | 8 recruits, ranks 2-3, 2 businesses | roster 20+, ranks 5-8, 4 businesses |
| + ads (cap used, ~60 %) | +£2,000 | +£14,000 | +£55,000 (about +30 %) |
| Spender, starter bundle on day 1-2 | + £15,000, 150 gems, 5+5 | | one-time only |
The curve keeps a cash shortage until about day 5 (that is the "sink pressure" that makes ads and the starter bundle attractive without blocking anything) and flips to surplus once businesses stack; sinks (training ranks, heat, projects) keep absorbing the surplus.

## 8. Shop catalogue (UI-agnostic data: `ShopCatalogue`, prices are suggestions; IDs are placeholders)
| Key | Kind | Contents | Suggested price | Notes |
|---|---|---|---|---|
| `gems_small` | pack | 50 gems | £0.99 / $0.99 | |
| `gems_medium` | pack | 280 gems | £4.99 | best-value badge |
| `gems_large` | pack | 600 gems | £9.99 | |
| `gems_huge` | pack | 1,400 gems | £19.99 | |
| `gems_vault` | pack | 3,800 gems | £49.99 | |
| `cash_small` | pack | £6,000 | £1.99 | |
| `cash_pack` | pack | £15,000 | £4.99 | |
| `cash_large` | pack | £42,000 | £12.99 | |
| `supplies_pack` | strategic | 12 supplies | £1.99 | |
| `intel_pack` | strategic | 12 intel | £1.99 | |
| `starter_bundle` | one-time | £15,000 + 150 gems + 5 supplies + 5 intel + cosmetic `cos_starter_scarf` | £4.99 (value ~£14) | appears after Mission 1, until bought; once per account (non-consumable semantics) |
| `limited_weekend` | limited, repeatable | £12,000 + 60 gems + 3 supplies + 3 intel | £2.99 | window of 48 h from first show, shown at most once per 14 days, never during play |
| `remove_ads` | non-consumable | NO INTERRUPTIONS (restorable) | £3.99 | **hidden and rejected unless interstitials are enabled and ads are not Disabled** (guardrail); rewarded ads stay available either way |
| `cos_outfit_ultras`, `cos_outfit_casuals`, `cos_banner_pack` | cosmetic, non-consumable | ownership id only (look is applied by the UI) | £2.99 / £2.99 / £1.99 | no stat effect |
Store product IDs (placeholders, `MonetizationConfig`): `com.REPLACE_ME.hooligan.<key>` for Android and iOS; consumables except starter/cosmetics/remove_ads.
Gem exchange (strategic, capped 3/day): 10 gems -> £1,000 | 5 supplies | 5 intel (cash rate lowered from £2,000 to keep pay-to-win in check).
No-ads rule, receipts, restore and Police wallet rules stay as in the guardrails: delivery is idempotent per `shop:<key>:<transaction>`, confirmed only after the wallet grant and receipt are saved, and **waits while Police is active** so Police never gets a firm's delayed purchase.

## 9. Central balance table
`EconomyBalanceTable` (`Assets/Resources/Economy/EconomyBalance.asset`, code defaults when the asset is missing): ad offers, global ad caps/cooldown, login track and week bonus, exchange rates and daily cap, level scale. Tuning = edit the asset, no code.

## 10. Anti-exploit rules
- Idempotent grants: ad reward callback guarded per attempt; login per claim; IAP per transaction token; the same grant can never run twice, also across reloads.
- Caps and cooldowns are persisted in `ShopState` (rolling 24 h window from the first offer) and use `max(clock, highestSeenUtc)` so rewinding the device clock never reopens a cap; a clock that jumps forward cannot beat the per-offer cooldown measured in session time. A forward jump can reopen a window (no server): `PlayFab` server time is the planned fix (open item).
- Rewards go to the save that started the attempt; if the save changed or Police is active at callback time nothing is granted (and nothing is lost: the cap is not consumed).
- Currency math is clamped to `MaxBalance`, negative amounts rejected; spend-then-grant exchanges are atomic.
- No offline income, no timers that pay while away. Login is a claim, not accrual.
- Ad rewards scale with campaign level but have fixed daily caps, so they cannot be farmed or stacked with the legacy ad.
- Purchases: one-time offers cannot be rebought; limited offer window is saved; dev/simulated store never runs in a device build (existing).
- Migration is additive: `EconomyVersion` 0 -> 1 only creates missing lists/fields; it grants nothing and never resets cash, roster, streak or receipts.

## 11. What the developer must supply (placeholders stay until then)
1. **PlayFab title ID** (cloud mirror, server time; backend is `IEconomyBackend`).
2. **Store product IDs** for every key in section 8, Google Play and App Store, set in `MonetizationConfig` (and `PurchasesConfiguration` for the legacy firm-cash service).
3. **Rewarded ads (AppLovin MAX, `AdsService`)**: MAX SDK key (`MonetizationConfig.maxSdkKey`) and rewarded ad-unit IDs for Android and iOS; import the MAX Unity plugin and set the `APPLOVIN_MAX` scripting define. Until then the build compiles and the editor shows the labelled simulation (`SIMULATED ADS`); a **device build without the SDK/keys shows the ad offers as unavailable and never fakes a reward**. Interstitials/banner stay off (`interstitialsEnabled=false`, client: rewarded only). The AdMob stack (`GameAdsService`, `AdsConfiguration`, `GameAdRewards`) is NOT used by the economy; it is left in place, unused by WP16.
4. UMP consent message / privacy options text (existing consent flow).
5. Final prices and tax tiers in both consoles; approval of these balance numbers.

## 12. Ad SDK decision and what can be removed later (22 Dec)
Developer chose AppLovin MAX. The economy's rewarded and daily-double ads run through `AdsService.ShowRewarded` (consent applied before init, reward only on MAX `OnAdReceivedReward`, editor = labelled simulation). AdMob code is **kept, not deleted**. Candidates for later removal once MAX is confirmed live: `GameAdsService`, `AdsConfiguration` asset, `GameAdRewards` (legacy £200 matchday grant, replace by `ad_cash`), `GamePurchasesService` ad hooks, the AdMob package/plugin, and `ModernCityHud` row "AD PRIVACY" (`GameAdsService.PrivacyOptionsRequired`, would need the MAX consent flow instead). Do the removal in a separate, tested change.

## 13. Client monetization rule check (22 Dec, vs Client_Messages_December_09 section 10)
- **Rewarded ads**: only on the player's tap on an offer; never automatic (no ad after match, mission, shift, during play, in recovery); no interstitial, no banner (`interstitialsEnabled=false`, `bannerEnabled` must stay false).
- **IAP sold for real money** (client's list): starter pack; money packs (`cash_*`) and resource packs (`gems_*`, `supplies_pack`, `intel_pack`); cosmetics/outfits/banners (`cos_*`, plus the scarf inside the starter pack); weekend bundle of the same currencies; optional no-ads only if forced ads ever exist. Cosmetics are ownership only and give no stat.
- **Never sold for real money**: recruit tokens/recruiting, healing kits, speed-ups, heat reducers/lay-low, upgrades, power packages. They are paid with in-game currency only (cash, supplies, intel; gems only through the capped exchange), which the player earns in play, by login track or by rewarded ads. `IapCatalog.IsAllowedPaidProduct` removes any product whose id names such an item, and a check asserts it.
- No pay-to-win: the paid packs are the same currencies that play and ads already give, with no exclusive strength; cash packs are small against mission income (tune after playtest).
