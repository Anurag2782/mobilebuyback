# Database design (PostgreSQL, EF Core code-first)
Money = `numeric(12,2)`; enums stored as text; `CreatedAt`/`UpdatedAt` (UTC) on every table. Create the first migration with
`dotnet ef migrations add InitialCreate --project src/MobileBuyback.Api --output-dir Data/Migrations` (required before production).

| Table | Purpose / key constraints |
|---|---|
| AdminUsers | login; unique NormalizedEmail; lockout fields; TokenVersion |
| Brands / DeviceModels / DeviceVariants | catalogue; variant has **BaseBuybackValue**; unique (Model, Ram, Storage) |
| ConditionQuestions / ConditionOptions | questionnaire; unique codes |
| PricingRules | one effect per answer: Deduction/Bonus/ManualReview/Ineligible, fixed or %, overlap group, dates |
| PricingSettings | one row: caps, minimum estimate, disclaimer, **PricingVersion** |
| PricingRuleAudits | who changed which rule/limit/base price (incl. imports), before/after JSON |
| BuybackRequests | submission; unique Reference; EstimatedAmount (never edited); final offer fields |
| QuoteSnapshots | frozen copy of the calculation (1 per request, jsonb) |
| RequestPhotos, RequestStatusHistory, PaymentRecords | children of a request |
| **ServiceablePincodes** | pincodes where pickup is offered; unique Pincode |
| **PickupSettings** | one row: enabled, same-day cut-off hour, next-day, slots ("10:00-13:00\|…"), minimum notice |
| **PickupBookings** | 0..1 per request: address, pincode, preferred date/slot, status (Requested/Confirmed/Completed/Cancelled), confirmed date/slot, note |

Relationships: Brand 1─* Model 1─* Variant 1─* Request 1─1 QuoteSnapshot / 0..1 PickupBooking; Request 1─* Photo/History/Payment. Catalogue FKs are `Restrict`; request children `Cascade`.
Seed: pricing limits, questionnaire + starter rules, pickup settings, first admin. Development also adds sample phones and sample pincodes (**illustrative only**).
