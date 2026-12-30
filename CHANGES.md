# Round 3 (30 December 2026): client requirements v2

A third database migration (`AddClientRequirementsV2`) runs on start. Run `scripts/backup.sh` first, deploy frontend and backend together.

## Done
- Screen and body questions allow several answers; single answers can be tapped again to clear.
- Email is optional. Without it there is no emailed reference, bill, emailed code or "Forgot reference".
- Copy button works on older and in-app browsers.
- Customer adds at least 2 photos before seeing the estimate.
- Fold inner-screen and S Pen questions added, switched OFF. In Admin > Questions add price rules, then switch them on.
- Request summary (view, print, save as PDF) for the customer, owner and agent.
- Owner can close a lead by hand (name, time and reason kept).
- Optional payment preference (UPI or bank) on the details page.
- Agent: "Reached Customer's Location", IMEI typed or scanned, customer number hidden after collection.
- Home page wording, "Before you hand it over" with drawings, resale value FAQ.
- Footer: Partner and Internship forms (Admin > Forms), four "Coming Soon" items, social links, email and address.
- Borderless logo mark; bouncing picture stopped.

## Not done (chargeable, waiting for payment)
Real-time admin popups, admin alert on arrival code, WhatsApp/SMS notifications, OTP at arrival and completion, and
mobile-number-only request lookup (it needs OTP to be safe). The email-based code switch built earlier stays OFF.

## Waiting for the client
- Full Aadhaar to admin: not enabled. Confirm the legal position first; only the last 4 digits are stored.
- The exact questionnaire restart point after OTP / requote.
- "Field executive in the logo area": which screen, and what a tap should open.
- Logo file, field executive photos, home page photos.
- Whether the footer should copy the whole reference layout.

---

# Round 2 (29 December 2026)

A second database migration (`AddStaffOtpPayeeFollowUps`) runs on start. It also changes "shop" to "store" in wording saved in the database. Run `scripts/backup.sh` first, and deploy frontend and backend together.

1. Agents no longer see the customer's mobile number once an inspection has been completed (it stays hidden if reopened).
2. Admin > Pickup agents > ID cards: name, ID number and photo for the owner and agents. Shown on the admin request page, and to the customer on Track once an agent is assigned.
3. "Shop" reads "Store" on screens, emails and messages. Setting names such as `SHOP_NAME` are unchanged.
4. Follow-up questions: Admin > Questions > "Ask this only when the answer is...". Add a pricing rule to each answer (Bonus adds, Deduction reduces).
5. ID proof is taken only after the customer accepts the price, and is required before any payment.
6. The saved ID number is shown as text; uploading a photo no longer wipes a number being typed. Aadhaar is still stored as the last 4 digits only.
7. Payment: save the customer's UPI ID or bank account, then scan the QR or open the UPI app. Money is not sent automatically: record the reference afterwards.
8. The agent sees the customer's answers. The recalculated price and the list of changes appear only after the inspection is completed.
9. One-time codes at agent arrival and before payment. Off by default: Admin > Pickup agents > One-time codes. Sent by email unless SMS (MSG91) is set in `.env`.

Also fixed: the server dropped detailed error messages, so users only saw "One or more validation errors occurred".

Example for point 4: ask "Is the phone under warranty?" (Yes / No), then add "How much warranty is left?" shown only when the answer is "Yes".

---

# Changes (28 December 2026)

## Before deploying
1. Change the password of the shop's Gmail account (the old one was inside the earlier zip).
2. Create a Gmail App Password and put it in `.env` as `EMAIL_APP_PASSWORD`; set `EMAIL_USER`.
3. In an existing server `.env`, put quotes around values with spaces: `SHOP_NAME="Recell Hub"`.
4. Deploy frontend and backend together. A database migration (`AddCataloguePictures`) runs on start.
5. An existing server uses `deploy/nginx/active/default.conf.template`. Copy the new
   `deploy/nginx/site-https.conf.template` over it, then recreate the nginx container:
   `docker compose -f docker-compose.prod.yml --env-file .env up -d --force-recreate nginx`
6. The frontend folder is now `frontend/` (the compose file expects that name).

## Fixed
- `/track/recover`, `/bill` and `/bill/<token>` showed "Not found".
- Email credentials removed from `appsettings*.json`; they come from the environment or `.env`.
- "Forgot reference": a code now only lists requests made with the email address it was sent to.
  A customer who used two addresses sees the requests of the address whose code they type.
- Removing an inspection photo or changing the ID details now needs the inspection to be completed again.
  Adding a photo does not.
- `.env.example` broke the scripts; the HTTP (staging) Nginx config refused photo uploads.
- `api-shapes.json` and `ContractShapes.cs` were out of step.

## New: pictures for brands and models
Admin > Catalogue > Pictures. Choose "No pictures" (default, as before), "Built-in artwork" or
"My uploaded pictures". Shown on the home brand picker and the brand, model and version steps.
Replace `frontend/public/catalog/phone.svg` to change the built-in phone drawing.

## Quick manual test
Upload a brand and a model picture, switch between the three options and reload the customer site each time.
