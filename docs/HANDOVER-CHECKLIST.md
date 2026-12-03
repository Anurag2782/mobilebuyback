# Client handover checklist
**Ownership and access**
- [ ] Domain registered in the shop owner's name; login details given to the owner
- [ ] VPS account in the shop owner's name (billing too); freelancer access removed or documented
- [ ] `.env` stored in the owner's password manager; the owner knows the server IP and domain
- [ ] Off-server backup account (cloud/second server) belongs to the owner
**Content**
- [ ] All sample brands, phones, prices, rules, pincodes and pickup slots replaced with real ones
- [ ] Shop name, phone, address set (`SITE`, `.env`); customer terms/privacy text reviewed by the owner (ideally a legal adviser) incl. retention period and the pickup address notice
- [ ] Owner decided which conditions are "needs inspection" vs "cannot be bought"; limits and minimum estimate set
- [ ] Owner has a process to verify ownership/ID in person (the site does not collect Aadhaar or ID copies)
**Security**
- [ ] Admin password changed from the seed value; only the owner knows it
- [ ] `smoke-test.sh` passes; HTTPS certificate valid; SSH uses keys only; ufw enabled
- [ ] Daily backup runs; **a restore was tested** (`verify-backup.sh`, ideally a full restore on a spare server)
**Training**
- [ ] Owner walked through ADMIN-GUIDE.md: a full request, an offer, a payment, a pickup confirmation, a price import, adding a pincode
- [ ] Owner knows who to call when something breaks and what is NOT covered (hosting/domain costs are separate)
**Running costs to tell the owner:** VPS, domain (yearly), optional off-server storage.
