# Merchant panel

A website where the staff of a shop see its card payments, filter them and refund them.
Built with C#, Blazor, ASP.NET Core Identity and SQL Server on .NET 11.

The payments come from [payment-orchestrator](https://github.com/dragunDaniel/payment-orchestrator). Its card processors are simulated, so no real money or card number is involved.

![List of payments with their status, processor and amount](docs/payments.png)

## Who can do what

| Role | See and filter payments | Refund |
|---|---|---|
| Operator | Yes | No |
| Admin | Yes | Yes |

The permission is checked twice. The panel does not show or accept the refund form from an operator, and the API rejects a refund if the token it receives does not say `Admin`.

## Refunding only once

![Confirmation of a refund, with the attempts to charge the payment](docs/refund.png)

A double click, a reloaded page or an answer that got lost must not send the money back twice.

- The API saves the refund as pending before it calls the processor, and the processor refunds a charge only once. Repeating a refund returns the same refund.
- If the processor does not confirm it, the payment stays in `Refund pending` and an admin can ask again.
- After a refund the panel redirects, so reloading the page does not send the form again.

To see it, refund the ARS 9,000 payment of the demo: its processor makes the refund and loses the first answer.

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

## Tests

```powershell
dotnet test
```

They need Docker running. They use the real panel with a temporary SQL Server, and replace only the payments API, which has its own tests in its own repository.

## Design decisions

- **The browser never talks to the API.** The panel signs a token for each request, with the name and role of the user, that is valid for one minute. The browser only holds the session cookie.
- **The pages have no JavaScript.** Blazor renders them on the server, and the filters are part of the address, so a filtered list can be saved or shared.
- **Any sign-in mistake looks the same.** An unknown user and a wrong password get the same message, and five wrong passwords lock the account for five minutes.
- **A form sent from another site is rejected.** .NET 11 checks where each form comes from, and a test covers it for refunds.
- **Dates are in Argentina's time**, in the list and in the filters, whatever the time zone of the server.

## Limits

- Refunds are always for the full amount.
- The two users come from the configuration. There is no page to add users or change passwords.
- It is set up to run on one computer. Publishing it needs HTTPS and a permanent place for the keys that protect the session cookies.
