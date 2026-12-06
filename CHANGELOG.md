# Changelog

## 1.1.0

- The shop's discount is now announced: on the truck screen for everyone, and on the host's own screen. Turn it off with `AnnounceDiscount`.
- Fixed items being free slightly more often than `Probability` says (5 gave about 6%).
- Config descriptions are clearer.

## 1.0.1

- Rewritten from scratch, based on the original by upgame.
- Fixed the mod failing to load on current R.E.P.O. versions (`ShopManager.ShopInitialize` gained an overload, which made the original patch ambiguous).
- Prices are now adjusted after the game computes them, instead of re-implementing the game's price formula, so future price changes don't break the mod.
- Discount odds now match the documented table (the first tier was 30% instead of 3%).

## 1.0.0

- Original release by upgame.
