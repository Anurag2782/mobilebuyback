# Testing the bill and other emails on your laptop (localhost)

The site sends three emails: **request received** (with the reference), **recovery code**, and the **purchase bill**. You can test them two ways. Use **Method B** first if you do not want to touch Gmail yet.

Before either method, set the shop details once, otherwise the bill says "TO BE CONFIGURED BY SHOP OWNER". In `backend/src/MobileBuyback.Api/appsettings.Development.json` add (or use user-secrets as below):
```json
"Shop": { "Name": "My Phone Shop", "Phone": "+91 90000 00000", "Address": "12 Main Road, Haridwar" }
```

## Method A: real Gmail (the same as production)
1. In the shop's Google account turn on **2-Step Verification**, then Google Account > Security > **App passwords** > create one (16 letters).
2. Store the settings as **user secrets** (kept outside the project, never committed). In PowerShell:
```
cd D:\Full-Stack-Projects\MobileBuyback\backend\src\MobileBuyback.Api
dotnet user-secrets init
dotnet user-secrets set "Email:User" "yourshop@gmail.com"
dotnet user-secrets set "Email:Password" "abcdefghijklmnop"
dotnet user-secrets set "Email:FromName" "My Phone Shop"
dotnet user-secrets set "Email:PublicBaseUrl" "http://localhost:4200"
```
`PublicBaseUrl` must be the address you open the site on (here the Angular dev server), because the link inside the bill email is built from it. Restart the API.
3. Log in as owner > **Pickups and pincodes > Email check** > type your own email > **Send test email**. It must say **Sent.** and the email must arrive (look in spam too).
If it says *"The email server refused the message"*: the app password is wrong, or it is your normal password, or 2-Step Verification is off.

## Method B: no Gmail, a local test mailbox (nothing leaves your computer)
1. Run a fake mail server with Docker (you already use Docker for the database):
```
docker run --rm -p 3000:80 -p 2525:25 rnwood/smtp4dev
```
Open **http://localhost:3000**: every email the site sends appears there, with its links.
2. Tell the API to use it:
```
dotnet user-secrets set "Email:Host" "localhost"
dotnet user-secrets set "Email:Port" "2525"
dotnet user-secrets set "Email:UseSsl" "false"
dotnet user-secrets set "Email:PublicBaseUrl" "http://localhost:4200"
```
(No user or password is needed in this mode.) Restart the API.
3. **Email check** > send a test: it appears at http://localhost:3000.

## Test the real bill email (either method)
1. Customer: submit a request with **your email address** (Method B: any address). Check the "request received" email (reference number + Track link).
2. Owner: confirm the pickup, assign an agent (or do the visit in the shop), complete the inspection, make the offer, accept, record payments equal to the offer, set **Completed**.
3. The bill is created automatically and emailed. On the request page the **Purchase bill** box shows **Sent** (or the exact reason it was not sent). Open the email, click **View or save your bill**: it opens `http://localhost:4200/bill/...`.
4. Try **Email the bill again**: a new email arrives; the link in the OLD email now says the bill was not found.
5. Forgotten reference: Track request > *Forgot your reference number?* > mobile > the code arrives by email.

## If nothing arrives
- Email check shows *not set up*: the API did not pick up the secrets (restart it; run `dotnet user-secrets list` in the API folder).
- *Sent* but nothing in the mailbox: spam folder; for Gmail, check the account's "Sent" folder; Method B: refresh the page.
- The link in the email points to a wrong address: fix `Email:PublicBaseUrl`.
- A request made before email existed has no email address: the owner can type one in the **Purchase bill** box and send.
