# API Documentation (public endpoints: Phase 4)

Base path: `/api`. JSON uses camelCase. Enums are strings (e.g. `"ManualReviewRequired"`).
Errors are RFC 7807 "problem details":
`{ "title": "Validation failed", "status": 400, "detail": "...", "errors": { "optionIds": ["Please answer: ..."] }, "traceId": "..." }`
Admin endpoints are added in Phases 5-6.

| Method | Path | Purpose | Rate limit |
|---|---|---|---|
| GET | /api/brands | Active brands that have at least one active, sellable model | - |
| GET | /api/devices?brandId= | Active models (optionally of one brand) | - |
| GET | /api/devices/{id}/variants | Active RAM/storage variants of a model (404 if inactive). Base prices are NOT exposed | - |
| GET | /api/condition-questions | Active questions with active options, in display order | - |
| POST | /api/quotes/calculate | Server-side price calculation, nothing is saved | 30 / min / IP |
| POST | /api/buyback-requests | Submit a request (multipart) | 5 / 10 min / IP |
| GET | /api/buyback-requests/{reference}/status | Status check; needs header `X-Status-Token` | 20 / min / IP |
| GET | /api/health , /api/health/ready | Liveness / database readiness | - |

## POST /api/quotes/calculate
Request: `{ "variantId": 12, "optionIds": [3, 9, 14, 40] }`

Response 200:
```json
{
  "variantId": 12, "brand": "Apple", "model": "iPhone 13", "ramGb": 4, "storageGb": 128,
  "outcome": "Estimated", "baseValue": 18000,
  "deductions": [{ "question": "What is the condition of the screen?", "label": "Minor scratches", "amount": 540 }],
  "bonuses": [],
  "totalDeductions": 540, "totalBonuses": 0, "estimatedValue": 17460,
  "warnings": [], "ineligibleReasons": [],
  "deductionCapApplied": false, "bonusCapApplied": false,
  "disclaimer": "This is an indicative estimate only. The final price is decided by the shop after physical inspection."
}
```
- `outcome`: `Estimated`, `ManualReviewRequired` (estimate shown with warnings) or `Ineligible` (`estimatedValue` is `null`, reasons listed; never a Rs 0 quote).
- Only rules actually charged are listed. Overlapping rules that were not charged are hidden from customers.
- 400: unknown/inactive option, required question unanswered, two answers to a single-choice question. 404: variant inactive/unknown. 422: no base price configured.

## POST /api/buyback-requests  (multipart/form-data)
- `payload` (text, JSON): `{ "customerName": "A. Kumar", "mobile": "98765 43210", "city": "Agra", "variantId": 12, "optionIds": [3,9,14,40], "expectedEstimate": 17460, "consentAccepted": true }`
- `photos` (0-5 files, JPG/PNG/WebP, 5 MB each; checked by extension, MIME type and real file signature)

The server **recalculates** the price; the browser's number is never trusted.
- 201: `{ "reference": "MB-2026-7KQ4XD", "statusToken": "...", "device": "...", "estimatedValue": 17460, "outcome": "Estimated", "warnings": [], "disclaimer": "...", "nextSteps": "...", "shopName": "...", "shopPhone": "...", "shopAddress": "..." }`
- 400: validation (name, mobile, city, consent, photos, answers). 
- 409 `Estimate changed`: the server price differs from `expectedEstimate`; response includes `currentEstimate`. The website then shows the new estimate for review.
- 422: the phone is ineligible, so it cannot be submitted (`reasons` included).
- 429: rate limit.
Saved atomically: request + quote snapshot + photo records + first status-history row. Photos are stored on disk with random names and are never publicly served.

## GET /api/buyback-requests/{reference}/status
Header `X-Status-Token: <statusToken>` -> `{ reference, device, status, estimatedValue, finalOfferAmount }`.
Wrong token and unknown reference both return the same 404. Only a hash of the token is stored. (No website page uses this yet: reserved for a later phase.)

---
# Admin endpoints (Phase 5)
All admin endpoints except login need the header `Authorization: Bearer <token>` (policy `AdminOnly`). Without a valid token the API answers 401.

| Method | Path | Purpose |
|---|---|---|
| POST | /api/admin/auth/login | Email + password -> `{ token, expiresAtUtc, email, displayName }`. 5 attempts / minute / IP |
| GET | /api/admin/auth/me | Current admin profile |
| POST | /api/admin/auth/change-password | `{ currentPassword, newPassword }` (10+ chars, a letter and a number) -> 204 |
| GET | /api/admin/dashboard | Counts per status + 5 latest requests |
| GET | /api/admin/buyback-requests | Query: `search` (reference or mobile digits), `status`, `from`, `to` (dates, inclusive), `page`, `pageSize` (max 50, default 20) |
| GET | /api/admin/buyback-requests/{id} | Full detail: customer, saved quote snapshot (answers and every rule line), photos, history, payments |
| PUT | /api/admin/buyback-requests/{id}/notes | `{ "notes": "..." }` internal inspection notes (max 4000) -> 204 |
| GET | /api/admin/buyback-requests/{id}/photos/{photoId} | The image file (private; never a public URL) |

Login security: a wrong email and a wrong password give the same 401 message and take similar time. After 5 wrong passwords the account is locked for 15 minutes (the lock counter and times are stored in AdminUsers). Failed attempts are logged by admin id only, never with the password.

Token notes: tokens last 60 minutes. "Logout" deletes the token in the browser (tokens are stateless, so a stolen token stays valid until it expires; the short life limits this). The website keeps the token in sessionStorage (cleared when the tab closes) and sends it only to /api/admin URLs.
Coming in Phase 6: offer, status and payment endpoints. Planned after that: catalogue and pricing-rule management endpoints.

---
# Offer, status and payment endpoints (Phase 6)
All need the admin token. Each returns the full, refreshed request detail (same shape as `GET /api/admin/buyback-requests/{id}`, which now also includes `totalPaid` and `allowedStatuses`).

| Method | Path | Body |
|---|---|---|
| PUT | /api/admin/buyback-requests/{id}/offer | `{ "amount": 15000, "reason": "Battery weaker than described" }` |
| PUT | /api/admin/buyback-requests/{id}/status | `{ "status": "Accepted", "note": "Customer agreed in shop" }` |
| POST | /api/admin/buyback-requests/{id}/payments | `{ "amount": 4000, "method": "Upi", "paymentReference": "UPI-9001", "paidAt": null, "notes": null }` |

`method`: `Cash`, `Upi`, `BankTransfer`, `Other`. `paidAt` is optional (default: now, stored as UTC).

## Status flow
```
New -> UnderReview -> OfferMade -> Accepted -> Completed
 |         |             |  ^          |
 |         |             |  +-- UnderReview (revise the offer)
 +---------+-------------+--> Rejected   (reason required)
 +---------+-------------+----> Cancelled (reason required)   Accepted -> Cancelled too
```
Completed, Rejected and Cancelled are final. Steps cannot be skipped. "OfferMade" is only reached by saving an offer (`/offer`), never by `/status`.

## Rules (all enforced by the server)
- **Offer**: allowed while New, UnderReview or OfferMade. Amount above zero, at most 2 decimals. A **reason is required whenever the offer differs from the estimate** (higher or lower). Saving it moves the request to OfferMade. The original estimate is never modified: both are stored.
- **Accepted** needs a saved offer. **Completed** needs payments recorded that **equal the final offer**. **Cancelled** is refused once any payment exists. Rejected/Cancelled need a written reason.
- **Payment**: only while Accepted. Amount above zero; the total paid can never exceed the final offer; UPI and bank transfer need a reference; the date cannot be in the future; a repeated reference on the same request is refused (409) to stop double-recording.
- Every action writes a status-history row (who, when, what).

Errors: 400 invalid values (field messages), 404 unknown request, 409 action not allowed in the current state (messages explain why).

---
# Catalogue and pricing management (Phase 6b)
All need the admin token. Validation errors are 400 with field messages; "already exists" and "still in use" problems are 409 with a plain-language message.

## Catalogue
| Method | Path | Notes |
|---|---|---|
| GET / POST | /api/admin/brands | `{ name, isActive, sortOrder }`. Names are unique (case-insensitive) |
| PUT / DELETE | /api/admin/brands/{id} | Delete only if the brand has no models, otherwise 409 (deactivate instead) |
| GET / POST | /api/admin/devices | GET `?brandId=`. `{ brandId, name, releaseYear?, description?, isActive }`. Name unique within the brand |
| PUT / DELETE | /api/admin/devices/{id} | Delete only if no versions and no model-specific rules. A model with versions cannot change brand |
| GET / POST | /api/admin/variants | GET `?deviceId=`. `{ deviceModelId, ramGb, storageGb, baseBuybackValue, isActive }`. RAM 1-64, storage 4-4096, price 0-1,00,00,000 (0 = not buying yet) |
| PUT / DELETE | /api/admin/variants/{id} | Once customers have requests for a version, its model/RAM/storage cannot change and it cannot be deleted (price and visibility still can) |

## Questions and answers
| Method | Path | Notes |
|---|---|---|
| GET | /api/admin/condition-questions | All questions (including hidden) with answers and how many rules each answer has |
| POST / PUT | /api/admin/condition-questions[/{id}] | `{ text, helpText?, category, selectionType, isRequired, isActive, sortOrder }`. Codes are generated and made unique |
| POST | /api/admin/condition-questions/{id}/options | `{ label, description?, isActive, sortOrder }` |
| PUT | /api/admin/condition-options/{id} | Same body |

## Pricing rules, limits and history
| Method | Path | Notes |
|---|---|---|
| GET | /api/admin/pricing-rules | `?optionId=` or `?questionId=` |
| POST / PUT / DELETE | /api/admin/pricing-rules[/{id}] | `{ conditionOptionId, deviceModelId?, name, kind, valueKind, value, overlapGroup?, requiresConditionOptionId?, customerMessage?, isActive, effectiveFrom?, effectiveTo? }` |
| GET / PUT | /api/admin/pricing-settings | Deduction/bonus caps, minimum estimate, percentage-bonus switch, disclaimer, current `pricingVersion` |
| GET | /api/admin/pricing-audit | `?page=&pageSize=` newest first: `{ action, pricingRuleId, changedByAdminId, at, beforeJson, afterJson, pricingVersionAfter }` |

Rule validation: deductions and bonuses need a value above zero (percentages up to 100, at most 2 decimals); manual-review and ineligible rules need a customer message and any amount/group is cleared; the end date must be after the start date; a rule cannot require its own answer. Dates are stored as UTC.

**Pricing version and audit:** every create / update / delete of a rule and every change to the limits increases `pricingVersion` and writes an audit row with the values before and after, in the same save. Base-price changes (`BaseValueSet`, `BaseValueChanged`) are audited too but do not change the version. Saved customer quotes are separate copies and are never affected.

---
# Pincode, pickup and Excel import (added after Phase 7)
**Public**
| Method | Path | Notes |
|---|---|---|
| GET | /api/pincodes/{pincode}/check | `{ pincode, serviceable, area, message }`. 400 for a malformed pincode. 60 / min / IP |
| GET | /api/pickup/options | `{ enabled, days: [{ date, label: "Today"/"Tomorrow", slots: [{ id, label }] }] }`; computed in India time from the owner's settings |
| POST | /api/buyback-requests | the payload may contain `pickup: { addressLine, landmark?, pincode, date: "yyyy-MM-dd", slot: "10:00-13:00" }`. The server re-checks the pincode, date and slot (400 with messages). The 201 response includes `pickup` (summary) |

**Admin** (token required)
| Method | Path | Notes |
|---|---|---|
| GET/POST/PUT/DELETE | /api/admin/pincodes[/{id}] | list (`?search=&page=`), add, edit/switch, delete |
| POST | /api/admin/pincodes/bulk | `{ text }` pasted pincodes → `{ added, reactivated, alreadyPresent, invalid[] }` |
| POST | /api/admin/pincodes/import | multipart `file` (.xlsx/.csv, column "Pincode", optional "Area") |
| GET | /api/admin/pickups | `?status=&date=&page=` pending first |
| PUT | /api/admin/pickups/{id} | `{ status: Confirmed/Completed/Cancelled, confirmedDate, confirmedSlot, note }`. Rules: Requested→Confirmed/Cancelled; Confirmed→Confirmed(reschedule)/Completed/Cancelled; cancel needs a note; date not in the past; 409 otherwise |
| GET/PUT | /api/admin/pickup-settings | enabled, same-day + cut-off hour, next-day, slots, minimum notice |
| GET | /api/admin/import/template, /api/admin/import/export | download .xlsx |
| POST | /api/admin/import/preview | multipart `file` → rows with action (Create/UpdatePrice/UpdateOther/Unchanged/Error), old/new price, messages, summary. Changes nothing |
| POST | /api/admin/import/apply | same file; all-or-nothing (400 listing problems if any row is invalid); audited |
The request detail now includes `pickup`, the list includes `hasPickup`, the dashboard `pendingPickups`.

---
# Customer tracking and admin password reset
`POST /api/buyback-requests/track` `{ reference, mobile }` -> status title/message, step-by-step `steps[]` (done/current/upcoming/stopped), estimate, final offer (+reason), total paid, pickup summary, shop contact. Same 404 for unknown reference and wrong mobile. Rate limited (20/min/IP). Internal notes are never returned.
Password reset (no web endpoint on purpose): `dotnet MobileBuyback.Api.dll --reset-admin-password <email>` with env `NEW_ADMIN_PASSWORD`, wrapped by `scripts/reset-admin-password.sh`.
