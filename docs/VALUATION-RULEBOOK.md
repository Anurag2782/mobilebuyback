# Valuation Rulebook

How the buyback estimate is calculated. The code is `backend/src/MobileBuyback.Api/Valuation/ValuationEngine.cs`.
The calculator is plain, deterministic C#. It does **not** use AI, and prices are **never** hard-coded: every number comes from
the database (variant base values, pricing rules, pricing settings) that the shop owner edits in the admin dashboard.

## 1. Formula

    Estimate = max(0, Base Buyback Value - Total Deductions + Total Bonuses)

- **Base Buyback Value**: what the shop will pay for a fully working phone in reference condition, set per exact variant
  (model + RAM + storage). It is not the new price and not the resale price.
- All percentage rules are a percentage of the **original base value**, never of an already-reduced amount.
  Example: two 10% deductions on Rs 10,000 = Rs 2,000 (not Rs 1,900).
- All amounts are rounded to 2 decimals (half rounds away from zero).
- No extra age depreciation is applied: the base value already reflects the model's age.

## 2. Rule types (one rule is attached to one answer option)

| Kind | Effect |
|---|---|
| Deduction | Subtracts a fixed amount or a % of base |
| Bonus | Adds a fixed amount or a % of base (percentage bonuses can be switched off globally) |
| ManualReview | The estimate is still shown, flagged "needs physical inspection" |
| Ineligible | The shop cannot buy the phone. **No price is shown** (never presented as Rs 0) with a reason |

## 3. Order of evaluation

1. Keep only rules that are **active**, **in their date window** (`EffectiveFrom <= now < EffectiveTo`), apply to this
   **model** (or all models), are **triggered** by a selected answer, and whose **required option** (if any) is also selected.
2. If any **Ineligible** rule matches: stop. Outcome = Ineligible, reasons are listed, no estimate.
3. **ManualReview** rules add warnings; Outcome = ManualReviewRequired (estimate still calculated).
4. Compute deductions and bonuses, applying the overlap rule (section 4).
5. Apply caps (section 5), compute the estimate, apply the minimum (section 5).

## 4. No double charging (overlap groups)

Rules sharing an **OverlapGroup** (e.g. `display`: cracked glass, display lines, touch issue, display not working) do not stack.
Only the **highest** amount in the group is charged; the others are recorded as "not charged: overlaps with ...".
Ties go to the lowest rule id so results are always the same. Group names are not case sensitive. Different groups do stack.
The same logic applies to bonuses.

## 5. Limits (PricingSettings)

- **Max deduction %** (default 70% of base) and optional **max deduction amount**: the lower limit wins.
- **Max bonus %** (default 10% of base) and optional **max bonus amount**: the lower limit wins.
- **Minimum estimate**: if the estimate is lower, it is raised to the minimum, but never above the base value.
- The estimate is never below zero.
- Settings with a percentage outside 0-100 are rejected.

## 6. Worked example (illustrative numbers only)

Base Rs 18,000. Screen scratches 5% = 900. Body dents 3% = 540. Battery 5% = 900. Warranty bonus Rs 500 (needs warranty proof).
Deductions 2,340, bonus 500 -> **Estimate Rs 16,160** (this is an automated test: `BriefExample_18000_gives_16160`).

## 7. Quote snapshot

When a customer submits a request, `QuoteSnapshotBuilder` copies into the `QuoteSnapshots` table: brand, model, RAM, storage, base value,
totals, outcome, pricing version, timestamp, every answer (question + option text as shown then) and every rule line with its amount.
These are plain copies, so later edits to prices, rules or names never change a past quote.

## 8. Final offer

The estimate is **indicative**. After inspecting the phone, the shop owner enters a final offer.
- The original estimate (and its snapshot) is never changed; the final offer is stored beside it, with who made it and when.
- A **reason is mandatory whenever the final offer is different from the estimate** (higher or lower).
- The offer can be revised while the request is New, Under review or Offer made. Once the customer accepts, it is locked.
- Payments are recorded manually and may never add up to more than the final offer; the purchase can be marked Completed only when payments equal the final offer.

## 9. Seeded rules are samples

The values created by the seeder are illustrative starting points, not verified market data. The shop owner must review every
percentage, amount, limit and policy choice (which conditions are Ineligible vs ManualReview) before going live.
