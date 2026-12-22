# WhatsApp payment requests

Admins send members a payment request on WhatsApp from the admin page **Betaalverzoeken** (`/admin/payment-requests`). SSSKL sends it itself, from the club's own WhatsApp Business number, through Meta's **WhatsApp Business Cloud API**. The admin doesn't need WhatsApp on their own phone.

- The list shows the members who order (not archived, pending, kiosk or review accounts). By default it shows those with a negative saldo, with their phone number and when they last got a request.
- The admin picks members and asks either what each one is short (their negative saldo) or a fixed amount. Members without a number, with nothing owed, or that WhatsApp refuses are listed with the reason. The rest are still sent.
- Phone numbers can be filled in on that page (the pencil or plus next to a member), in the user dialog on the Gebruikers page, and by members themselves in their settings (website and app). They're stored as `+31612345678`. Dutch numbers starting with 0 get +31.
- Each request that went out gets an audit entry (`TopUp.PaymentRequested`), which the page uses for "Laatst gevraagd".

## What the member gets

Messages a business starts must use a **template** that Meta approved. SSSKL sends the template named in `WhatsApp:PaymentRequestTemplate` (default `betaalverzoek`) with three body parameters, in this order:

| Placeholder | Value | Example |
|---|---|---|
| `{{1}}` | first name | Anna |
| `{{2}}` | the amount asked | € 12,50 |
| `{{3}}` | current saldo | € -12,50 |

Suggested template (category **Utility**, language **Dutch**, `nl`):

> Hoi {{1}}, je saldo bij SSSKL staat op {{3}}. Wil je {{2}} overmaken? Zo waardeer je op: https://ssskl.scoutingwilo.nl/orders/saldo?opwaarderen=1

The link opens Mijn saldo with "Zo waardeer je op" folded open (IBAN, payment link, QR from the global settings). You can also add a URL button with that link instead of the link in the text. Meta wants example values when you submit the template, for example Anna, € 12,50 and € -12,50. A template doesn't start or end with a placeholder, which is why the link is at the end.

You can change the wording, but keep the three placeholders in this order. If you add or remove one, Meta refuses every message (error 132000, which the page shows).

## Setup

1. **Meta Business portfolio** for the club (business.facebook.com). Business verification is optional at the start. Without it, a number can start conversations with 250 different people per 24 hours, which is enough for a club.
2. **App**: on developers.facebook.com, create an app of type *Business* and add the **WhatsApp** product. This creates a WhatsApp Business account with a test number, which can only message up to 5 numbers you add as test recipients.
3. **Phone number**: in WhatsApp Manager, add the club's number. It must be able to receive a text or call for verification, and it can't be in use in the WhatsApp or WhatsApp Business app at the same time (remove it there first, or use a new number). Meta also reviews the display name (for example "SSSKL Scouting Wilo").
4. **Payment method**: add a card to the WhatsApp Business account. Production numbers can't send templates without one.
5. **Template**: create it in WhatsApp Manager → Message templates (see above) and wait for approval. This usually takes minutes to hours.
6. **Token**: in Business settings → Users → System users, create a system user (admin role). Assign it the app and the WhatsApp Business account (full control), then generate a token that never expires, with `whatsapp_business_messaging` and `whatsapp_business_management`. Don't use the temporary token from the app dashboard, because it expires after 24 hours.
7. **Phone number id**: in the app's WhatsApp → API Setup, copy the *Phone number ID* (a long number, not the phone number itself).
8. **Configure the API** (App Service → Environment variables, or `.env` for Docker):

   | Setting | Value |
   |---|---|
   | `WhatsApp__AccessToken` | the system user token (secret) |
   | `WhatsApp__PhoneNumberId` | the phone number id |
   | `WhatsApp__PaymentRequestTemplate` | optional, default `betaalverzoek` |
   | `WhatsApp__TemplateLanguage` | optional, default `nl` (as approved) |
   | `WhatsApp__GraphApiVersion` | optional, default `v24.0`; Meta supports a version for about two years |

   Without the token and phone number id, the page shows "WhatsApp is nog niet gekoppeld" and nothing can be sent. Phone numbers can still be entered.

## Costs and rules

- Meta charges per delivered template message. In December 2026, third-party price lists gave about **US$ 0.05 per utility message to a Dutch number**. Check Meta's rate card ("Pricing on the WhatsApp Business Platform") for the current price. Utility templates sent while the member is in an open 24-hour conversation (they messaged the club number in the last 24 hours) are free.
- WhatsApp's Business Messaging Policy requires that people **opted in** to messages from the club. Tell members that the phone number in SSSKL is used for payment requests on WhatsApp (the phone field says so). Members who block or report the number lower its quality rating, and Meta can limit or pause the number or the template.
- Meta answering the request only means it accepted the message. A message to a number that isn't on WhatsApp can still fail afterwards (error 131026). SSSKL doesn't receive delivery receipts yet: that needs a webhook, a possible follow-up.
- The API doesn't retry a failed send (Meta has no idempotency key, so a retry could send the same request twice). If the page says WhatsApp wasn't reachable, check in WhatsApp Manager whether it went out before sending again.

## Code

- `Application/Features/PaymentRequests` (`GetPaymentRequestOverview`, `SendPaymentRequests`), `Web/Controllers/v1/PaymentRequestController` (`GET`/`POST v1/paymentrequest`, Admin).
- `PUT v1/applicationuser/{id}/phonenumber` (Admin) sets or clears a member's number through `UpdateUserCommand` (normalised and audited like any user update).
- `Application/Util/PhoneNumbers` normalises numbers. The SPA mirrors it in `shared/utils/phone-number.ts`.
- `Contracts/Services/IWhatsAppSender`, `Infrastructure/Services/WhatsApp/WhatsAppCloudSender` (`WhatsAppOptions`, section `WhatsApp`). Error codes are translated for the admin in `WhatsAppCloudSender.Describe`.
- SPA: `features/admin/payment-requests`. Integration tests use `FakeWhatsAppSender` (`SssklWebApplicationFactory.WhatsApp`).
