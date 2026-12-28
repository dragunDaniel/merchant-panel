<p>
  <img src="docs/cover.png" width="100%" alt="Merchant panel. See, filter and refund card payments. Two of its screens: the list of payments, and one payment with the button that refunds it.">
</p>

A website where the staff of a shop see its card payments, filter them and refund them, **each person with what their role allows**.

![.NET 11](https://img.shields.io/badge/.NET-11-0d5c46)
![C#](https://img.shields.io/badge/C%23-0d5c46)
![Blazor](https://img.shields.io/badge/Blazor-0d5c46)
![ASP.NET Core Identity](https://img.shields.io/badge/ASP.NET_Core_Identity-0d5c46)
![SQL Server 2025](https://img.shields.io/badge/SQL_Server-2025-0d5c46)
![xUnit](https://img.shields.io/badge/xUnit-0d5c46)

> [!NOTE]
> The payments come from [payment-orchestrator](https://github.com/dragunDaniel/payment-orchestrator), whose card processors are simulated. No real money or card number is involved.

## See it work

An administrator opens a payment, confirms its refund and finds it as `Refunded` in the list.

<p>
  <picture>
    <source media="(prefers-reduced-motion: reduce)" srcset="docs/refund.png">
    <img src="docs/demo.gif" width="100%" alt="Recording of a refund: the list of payments, a payment of ARS 5,000 with its attempts, the confirmation of the refund, and the list again with that payment as refunded.">
  </picture>
</p>

It works on a phone too, and follows the light or dark mode of each person.

<p align="center">
  <img src="docs/phone-light.png" width="300" alt="The list of payments on a phone, in light mode">
  <img src="docs/phone-dark.png" width="300" alt="A payment with the confirmation of its refund on a phone, in dark mode">
</p>

## Who can do what

| Role | See and filter payments | Refund |
|---|:-:|:-:|
| Operator | Yes | No |
| Admin | Yes | Yes |

The permission is checked twice. The panel does not show or accept the refund form from an operator, and the API rejects a refund if the token it receives does not say `Admin`.

## Refunding only once

A double click, a reloaded page or an answer that got lost must not send the money back twice. This is what happens when the answer gets lost:

```mermaid
sequenceDiagram
    actor Admin
    participant Panel
    participant API as Payments API
    participant Card as Card processor
    Admin->>Panel: Refund
    Panel->>API: Refund, as this admin
    API->>API: Save it as pending
    API->>Card: Refund the charge
    Card--xAPI: Refunded (the answer is lost)
    API-->>Panel: Not confirmed yet
    Panel-->>Admin: Refund pending
    Admin->>Panel: Ask again
    Panel->>API: Refund, as this admin
    API->>Card: Refund the charge
    Card-->>API: The refund that was already made
    API-->>Panel: Refunded
    Panel-->>Admin: Refunded
```

- The API saves the refund as pending before it calls the processor, and the processor refunds a charge only once. Repeating a refund returns the same refund.
- If the processor does not confirm it, the payment stays in `Refund pending` and an admin can ask again.
- After a refund the panel redirects, so reloading the page does not send the form again.

To see it, refund the ARS 9,000 payment of the demo: its processor makes the refund and loses the first answer.

## Three projects that work together

```mermaid
flowchart LR
    panel[merchant-panel] --> api[payment-orchestrator]
    billing[subscription-billing] --> api
    api --> alpha[(Alpha)]
    api --> beta[(Beta)]
    style panel fill:#0d5c46,stroke:#7fc4a8,color:#ffffff
```

| Project | What it does |
|---|---|
| [payment-orchestrator](https://github.com/dragunDaniel/payment-orchestrator) | Charges and refunds the cards |
| **merchant-panel** | Shows those payments to the staff of the shop, and refunds them |
| [subscription-billing](https://github.com/dragunDaniel/subscription-billing) | Charges monthly subscriptions through the same API |

## Run it

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download) and Docker. Commands are for PowerShell.

1. Clone both repositories into the same folder.

   ```powershell
   git clone https://github.com/dragunDaniel/payment-orchestrator
   git clone https://github.com/dragunDaniel/merchant-panel
   ```

2. Start the API and leave it running. The first time takes longer, because it downloads SQL Server. Go on when it shows the API address.

   ```powershell
   ./payment-orchestrator/scripts/start.ps1
   ```

3. In another terminal, create some payments and start the panel.

   ```powershell
   ./payment-orchestrator/scripts/demo.ps1
   ./merchant-panel/scripts/start.ps1
   ```

4. Open <http://localhost:5200>. The users are `admin` and `operator`. Their passwords are random and are in `merchant-panel/.env`.

If Windows blocks a script, run it with `powershell -ExecutionPolicy Bypass -File`, followed by its path.

`Ctrl+C` stops the panel.

To use other passwords, change them in `merchant-panel/.env` and start the panel again. They need an uppercase letter, a lowercase letter, a number and a symbol.

## Design decisions

- **The browser never talks to the API.** The panel signs a token for each request, with the name and role of the user, that is valid for one minute. The browser only holds the session cookie.
- **The pages have no JavaScript.** Blazor renders them on the server, and the filters are part of the address, so a filtered list can be saved or shared.
- **Any sign-in mistake looks the same.** An unknown user and a wrong password get the same message, and five wrong passwords lock the account for five minutes.
- **A form sent from another site is rejected.** .NET 11 checks where each form comes from, and a test covers it for refunds.
- **Dates are in Argentina's time**, in the list and in the filters, whatever the time zone of the server.

## Where to look in the code

| File | What it does |
|---|---|
| [PaymentsClient.cs](src/MerchantPanel/Payments/PaymentsClient.cs) | Calls the API and signs the token of each request. Start here |
| [PaymentDetails.razor](src/MerchantPanel/Components/Pages/PaymentDetails.razor) | A payment, its attempts and the refund form |
| [PaymentList.razor](src/MerchantPanel/Components/Pages/PaymentList.razor) | The list, its filters and its pages |
| [Login.razor](src/MerchantPanel/Components/Pages/Login.razor), [StaffAccounts.cs](src/MerchantPanel/Accounts/StaffAccounts.cs) | The sign-in, and the user of each role |
| [RefundTests.cs](tests/MerchantPanel.Tests/RefundTests.cs) | Who can refund, lost answers and forms sent from another site, tested |

## Tests

```powershell
dotnet test
```

They need Docker running. They use the real panel with a temporary SQL Server, and replace only the payments API, which has its own tests in its own repository.

## Limits

- Refunds are always for the full amount.
- The two users come from the configuration. There is no page to add users or change passwords.
- It is set up to run on one computer. Publishing it needs HTTPS and a permanent place for the keys that protect the session cookies.
