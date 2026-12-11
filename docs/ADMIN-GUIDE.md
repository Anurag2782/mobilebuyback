# Admin guide for the shop owner
Open `https://YOUR-DOMAIN/admin`. **First: Account → change the password.**

## Daily routine
1. **Dashboard**: counts of New requests, Pickups to confirm, etc. Click a number to open that list.
2. Open a request. You see the customer, phone, estimate (and how it was worked out), answers and photos.
3. **Home pickup requests**: the request shows a *Home pickup* box with the address and the time the customer wants. Call the customer, then **Confirm pickup** (you may change date/slot), later **Mark phone collected**, or **Cancel pickup** (write why). The Pickups list (Pickups and pincodes → Pickup requests) shows all of them, pending first.
4. Inspect the phone → **Status: Under review**. Save inspection findings in **Internal notes**.
5. **Final offer**: enter your price; if it differs from the estimate you must write why. Status becomes *Offer made*. The original estimate is always kept.
6. Customer agrees → **Accepted**; otherwise **Rejected** (with reason). When you pay: **Record a payment** (UPI/bank needs the reference). When fully paid → **Completed**.
The system will not let you skip steps, overpay, change an accepted offer, or cancel after paying. Everything is saved in the request's History.

## Phones and prices
**Phones and prices**: brands, models, versions (RAM+storage) with the **base buyback value** (what you pay for a perfect phone; 0 = not buying online yet). Hide items with "Show to customers"; items customers already used cannot be deleted.
**Import / export (Excel)**: download the template or export current prices, edit in Excel (Brand, Model, RAM (GB), Storage (GB), Base buyback value; optional Release year, Active Yes/No), upload, read the **preview** (new / price change / problem), then **Apply**. If any row has a problem nothing is imported. Every price change is logged.

## Pricing rules
Each rule says what happens when a customer picks an answer: **Deduction** (% of the original base price or fixed ₹), **Bonus**, **Needs manual inspection**, or **Cannot be bought** (customer sees your message). Rules in the same **overlap group** never add up (only the highest counts). **Limits** cap total deductions/bonus and set a minimum estimate and the disclaimer. **Questions and answers** can be reworded, reordered, hidden or added. **Change history** shows who changed what.

## Service area and pickup times
**Pickups and pincodes → Service area**: the list of pincodes where you offer pickup. Add one, paste many (spaces/commas/new lines), or upload Excel/CSV (column "Pincode", optional "Area"). Switch a pincode off or delete it any time.
**Pickup requests and times → Pickup times and rules**: switch pickup on/off, same-day (only before a cut-off hour, with minimum notice), next-day, and the time slots (one per line, like `10:00-13:00`).

The example prices, rules and pincodes that come with the software are **samples only**. Replace them with your own before opening to customers.

## Forgot your password?
There is no "reset by email" (the system sends no emails). For safety the reset can only be done on the server, by the person who manages it:
`cd MobileBuyback && ./scripts/reset-admin-password.sh your@email.com` (it asks for the new password twice). This also unlocks the account and signs out all old sessions.

## Customers can track their request
Customers use **Track request** on the website (reference number + the mobile number they gave) to see each step: received, pickup, inspection, final offer, payment. Keep your statuses and pickup confirmations up to date so they see the right step.
