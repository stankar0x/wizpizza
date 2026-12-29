# WizPizza

A pizza order builder and an order service, built as the take-home exercise "Pizza-Driven Development".

- **Order service:** ASP.NET Core API in Docker. Prices orders, stores them in SQLite, and manages their lifecycle.
- **Order builder:** interactive command-line app on your machine. Shows the total from the service after every change.

Design, decisions and assumptions:
- Build plan and requirements: [docs/PLAN.md](docs/PLAN.md)
- Architecture decisions: [docs/adrs](docs/adrs/README.md)
- Rules for AI agents: [AGENTS.md](AGENTS.md)

## Prerequisites
- .NET 11 SDK (`dotnet --version` prints 11.x)
- Docker Desktop, running (`docker info` prints a Server section)
- git

## Run it
```
docker compose up --build        # terminal 1: order service on http://localhost:8080
dotnet run --project src/WizPizza.Cli   # terminal 2: order builder
```

## Run the tests
```
dotnet test
```

## Promo expiry tests (ADR-0013)
These tests cover disabling (expiring) and enabling promo codes. Run them with `dotnet test`, or one project at a time with `dotnet test tests/<project>`.

**Scope:** enabling and disabling codes is done only in the seed file (`seed/menu.json`), and only for tests. There is no admin panel, so this is not an operator feature. The `promos enable` and `promos disable` commands and `PUT /promos/{code}` exist for the tests and the manual steps, and they have no access control.

| Project | Test | What it proves |
|---|---|---|
| Domain | `An_expired_promo_is_refused_with_a_clear_message` | An expired code is refused with `Promo code X has expired.` |
| Domain | `An_active_promo_is_still_applied` | An active code still gives its discount |
| Domain | `A_promo_is_active_unless_it_says_otherwise` | A new promo defaults to active |
| Domain | `An_expired_promo_does_not_change_an_order_without_a_promo` | An order with no code is priced as before |
| Infrastructure | `A_promo_is_active_when_it_has_never_been_changed` | Codes with no stored state are active, so existing volumes work |
| Infrastructure | `Disabling_a_promo_is_read_back_as_inactive_and_the_others_stay_active` | Disabling one code leaves the others active |
| Infrastructure | `Enabling_a_disabled_promo_makes_it_active_again` | A disabled code can be turned back on |
| Infrastructure | `Setting_the_flag_for_an_unknown_code_reports_not_found_and_changes_nothing` | An unknown code is reported and nothing is written |
| Infrastructure | `A_seed_entry_with_enabled_false_starts_the_code_expired` | `"enabled": false` in the seed starts the code expired |
| Infrastructure | `A_seed_upgrade_sets_the_enabled_flag_it_carries_over_an_earlier_api_change` | A higher seed version overrides an earlier API change |
| Infrastructure | `Editing_enabled_without_raising_the_version_changes_nothing` | An edit to the seed does nothing until the version is raised |
| Api | `Get_promos_lists_each_code_with_its_active_flag` | `GET /promos` shows each code's flag |
| Api | `Disabling_a_promo_shows_it_as_inactive_and_refuses_it_in_a_quote` | `PUT /promos/{code}` expires a code, and a quote with it returns HTTP 400 |
| Api | `Enabling_a_disabled_promo_applies_it_again` | Re-enabling restores the discount |
| Api | `A_code_disabled_in_the_seed_is_listed_as_expired_and_refused` | `SUMMER20` from the seed is expired from the start |
| Api | `Disabling_an_unknown_code_returns_not_found_with_a_message` | `PUT` on an unknown code returns HTTP 404 with a message |
| Cli | `Promos_lists_each_code_as_active_or_expired` | `promos` prints each code with its state |
| Cli | `Promos_disable_sends_the_flag_and_says_the_code_is_expired` | `promos disable` sends `active: false` and reports the result |
| Cli | `Promos_enable_sends_the_flag_and_says_the_code_is_active` | `promos enable` sends `active: true` and reports the result |
| Cli | `Promos_disable_of_an_unknown_code_shows_the_service_message` | The CLI shows the service's not-found message |
| Cli | `Promos_without_a_service_says_it_cannot_be_reached` | The CLI reports an unreachable service |
| Cli | `Promos_enable_without_a_code_prints_usage` | A missing code prints the usage line and sends nothing |


## Run and test it manually
_This section is written for someone who has never seen the project. Each step gives the exact command and the result to expect. The build, test and Docker steps were checked from a fresh clone; see [Fresh clone check](#fresh-clone-check)._

1. **Check prerequisites.** Run the three commands under Prerequisites. Each should print a version or a Server section.
2. **Start the service.** Run `docker compose up --build` and leave it running. In a second terminal, run `curl http://localhost:8080/menu`. Expect JSON starting with `{"sizes":[{"code":"small","name":"Small","price":5.00},...`.
3. **Start the order builder.** In the second terminal, run `dotnet run --project src/WizPizza.Cli`, then type `menu`. Expect:
   ```
   Sizes:
     Small    $5.00
     Medium   $7.00
     Large    $12.00
   Toppings:
     Pepperoni (basic, double allowed)
     ...
   ```
   Type `quit` to exit.
4. **Build an order.** In the order builder, type `add 1 small pepperoni`. Expect the order listing and a total:
   ```
   Order:
     1. 1 x Small pizza: Pepperoni  $5.40
   Subtotal: $5.40
   Tax: $0.35
   Tip: $0.00
   Total: $5.75
   ```
   Pricing check: a small pizza with one basic topping is $5.00 + 8% of $5.00 = $5.40. Tax is 6.5% of $5.40, which is $0.351, rounded to $0.35.
5. **Doubles and more lines.** Type `add 2 large double:pepperoni onions`. Expect `2 x Large pizza: Double Pepperoni, Onions  $29.76` and a subtotal of $35.16 (with step 4's line), tax of $2.29 and a total of $37.45. Check: one large double pepperoni plus onions is $12.00 + $1.92 + $0.96 = $14.88, times 2 = $29.76.
6. **Remove a line.** Type `remove 1`. The small pizza goes and the total updates. Type `show` to see the order again. Type `remove 9` to see `No line 9.`
7. **Invalid input.** Each of these is refused, and the order does not change:
   - `add 1 large double:onions` → `Order not changed:` then `Onions cannot be doubled.`
   - `add two large` → `Quantity must be a whole number.`
   - `add 1` → `Usage: add <quantity> <size> [toppings]`
   - `add 1 small pepperoni pepperoni` → `Pepperoni is listed twice; ask for it as Double instead.`
   - `add 51 small` → `An order can have at most 50 pizzas; this order has 51.`
8. **Service stopped.** Stop the service (step 26), then type `show`. Expect `Cannot reach the order service at http://localhost:8080/. The total is out of date.` and the last known total (`Last known total: ...`). Start the service again to continue.
9. **Quote directly.** `curl -X POST http://localhost:8080/quotes -H "Content-Type: application/json" -d "{\"lines\":[{\"size\":\"small\",\"quantity\":1,\"toppings\":[{\"topping\":\"pepperoni\",\"double\":false}]}]}"` returns `{"subtotal":5.40,...}`. A doubled onion returns HTTP 400 with `{"errors":["Onions cannot be doubled."]}`.
10. **Tax.** Tax is 6.5% of the subtotal. With `add 4 small` the order shows `Subtotal: $20.00`, `Tax: $1.30`, `Tip: $0.00`, `Total: $21.30`.
11. **Tip.** Type `tip 15%`: the tip is 15% of the bill (subtotal plus tax) and is not taxed. Expect `Tip: $3.20` and `Total: $24.50`, because 15% of $21.30 is $3.195, which rounds half-up to $3.20. Type `tip $2.50` for a dollar tip: expect `Total: $23.80`. Type `tip none` to remove it.
12. **Invalid tips.** Each is refused and the previous tip stays:
    - `tip 150%` → `Tip percentage cannot be more than 100.`
    - `tip $600` → `Tip cannot be more than $500.00.`
    - `tip $2.505` → `Tip must have at most 2 decimal places.`
    - `tip lots` → `Tip must be like $2.50, 15%, or none.`
13. **Promo ILOVEPIZZA.** Type `promo ILOVEPIZZA` with `add 4 small` on the order. Expect `Discount (ILOVEPIZZA): -$2.00`, `Tax: $1.17` and `Total: $19.17`. The discount comes off before tax: $18.00 taxable, 6.5% of that is $1.17.
14. **Promo SAVE5.** Type `promo none`, then `add 1 small` to make the order $25.00 with `add 4 small`. Type `promo SAVE5`: expect `Discount (SAVE5): -$5.00`. The code is not case-sensitive, so `promo save5` works too. SAVE5 needs the subtotal to be over $20.00: with only $20.00 of pizza (for example `add 4 small`), expect `Note: SAVE5 is not applied: the order must be over $20.00 before tax.` and no discount. The code stays on the order and applies again once the order is over $20.00.
15. **One promo per order.** With SAVE5 on the order, type `promo ILOVEPIZZA`. Expect `Only one promo code per order. Remove SAVE5 with 'promo none' first.` Type `promo none` to remove it.
16. **Send an order.** Start the service (step 2) and in the order builder build `add 1 small pepperoni` (the total is $5.75). Type `send`. Expect `Order sent. Your order number is <id>. Status: Not Started.`, where `<id>` is a 32-character hex string. The order is now stored in the service.
    - **Price change.** The CLI always quotes first, so a stale total is hard to produce by hand. Use curl with a total that does not match the menu: `curl -i -X POST http://localhost:8080/orders -H "Content-Type: application/json" -H "Idempotency-Key: check-price-1" -d "{\"lines\":[{\"size\":\"small\",\"quantity\":1,\"toppings\":[{\"topping\":\"pepperoni\",\"double\":false}]}],\"expectedTotal\":4.00}"` returns HTTP 409 with `"The price changed. Review the new total and send again."` and the current quote (total 5.75). Nothing is stored.
    - **Retry without duplicates.** Send the curl request above with a correct `"expectedTotal":5.75` and `Idempotency-Key: check-retry-1`, twice. The first returns HTTP 201 with an order ID; the second returns HTTP 200 with the same ID. Then send the same key with a different body (for example `"size":"large"`, `"expectedTotal":13.00`) and expect HTTP 409 with `"Idempotency-Key was already used for a different order."`.
    - **Restart keeps orders.** Run `docker compose restart api`, wait five seconds, and repeat the retry above. The ID is unchanged, so the order survived the restart.
17. **Look up an order.** Type `status <id>` with the id from step 16. Expect `Order <id> is Not Started.` and the order listing. The same over HTTP: `curl http://localhost:8080/orders/<id>` returns the order with its `version` (1).
18. **Edit a placed order.** Type `edit <id>`. Expect `Editing order <id>.` and the order from step 16 (one small pepperoni, `Total: $5.75`). Type `add 1 large`: expect `Total: $18.53`, because the subtotal is $17.40 and tax is $1.13. Type `save`. Expect `Order <id> saved.` and `status <id>` now shows `version` 2.
    - **Stale version.** `curl -i -X PUT http://localhost:8080/orders/<id> -H "Content-Type: application/json" -d "{\"version\":1,\"lines\":[{\"size\":\"large\",\"quantity\":1,\"toppings\":[]}],\"tip\":null,\"promoCode\":null,\"expectedTotal\":12.78}"` returns HTTP 409 with `"The order changed since you loaded it. Reload it and try again."`. Nothing changed.
    - **Price moved.** The same request with `"version":2` and `"expectedTotal":1.00` returns HTTP 409 with `"The price changed. Review the new total and send again."` and the current quote (total $12.78).
19. **A started order is locked.** Type `kitchen advance <id>`. Expect `Order <id> is now Started.` Then `edit <id>` expects `Order <id> is Started and cannot be changed.` and `cancel <id>` expects `  Only orders that have not started can be cancelled.`
20. **Cancel.** Send a new order (as in step 16), type `cancel <id>`: expect `Order <id> is cancelled.`. Cancelling again is accepted with the same message. Then `kitchen advance <id>` expects `  This order is Cancelled and cannot be advanced.`
21. **Walk the kitchen.** Send a new order, then `kitchen advance <id>` four times. Expect `Started`, `Ready for Pickup`, `Delivered`, and then `  This order is Delivered and cannot be advanced.`
22. **Auto-advance timer.** The timer is off by default. Stop the service if it is running (`docker compose down`), then start it with a two-second tick: `docker compose run -d --service-ports api --auto-advance 2s`. Wait five seconds. Send an order (as in step 16) and type `status <id>` now and again after about 2, 4 and 6 seconds. Expect `Started`, then `Ready for Pickup`, then `Delivered`, one step per tick. Then `status <id>` stays `Delivered`. The duration takes `ms`, `s` or `m`, for example `500ms`, `30s` or `2m`.
    - Stop the timer's service with `docker compose down`. An order that was cancelled stays `Cancelled` under the timer.
23. **Resume after a restart.** The builder keeps its order in `~/.wizpizza/order-state.json` after each change (set `WIZPIZZA_STATE_PATH` to use another file).
    - **Draft.** With the service running, type `add 1 small pepperoni`, then `quit`. Start the builder again with `dotnet run --project src/WizPizza.Cli`. Expect `Loaded your order from an earlier session.` and the order listing, with `Total: $5.75`, and no question.
    - **Unconfirmed send.** Type `send` now, then `quit` after the service is down: stop it with `docker compose stop api`, start the builder, `add 1 small pepperoni`, `send`, `quit` (expect `Cannot reach the order service ... Send again to retry`). Start the service again with `docker compose start api`, then start the builder. Expect `This order was not confirmed as sent. Send it now? (yes/no)`. Type `yes`: expect `Order sent. Your order number is <id>.` The file is removed once the order is placed. Typing `no` instead keeps the order, and `send` later uses the same key, so it cannot be placed twice.
24. **Run the automated tests.** From the repository root run `dotnet test`. Expect each of the four test projects (Domain, Infrastructure, Api, Cli) to end with `Passed!` and `Failed: 0`. The tests do not need the Docker service to be running.
25. **Reset the data.** Run `docker compose down -v`. The `-v` deletes the `wizpizza-data` volume, so every order is removed. Run `docker compose up --build` again and `curl http://localhost:8080/menu`: the menu is loaded from the seed file again. An order from before the reset gives `Order <id> was not found.` for `status <id>`.
26. **Stop the service.** In the first terminal press `Ctrl+C`, then run `docker compose down`. The menu data and orders stay on the `wizpizza-data` volume.
27. **Expire a promo code (ADR-0013).** Start the service (step 2) and open the order builder. Type `promos`. Expect `  ILOVEPIZZA  active`, `  SAVE5  active` and `  SUMMER20  expired` (the seed ships SUMMER20 disabled, see step 30). Type `promos disable SAVE5`. Expect `SAVE5 is now expired.` Then check the service directly: `curl -X POST http://localhost:8080/quotes -H "Content-Type: application/json" -d "{\"lines\":[{\"size\":\"small\",\"quantity\":4,\"toppings\":[]}],\"promoCode\":\"SAVE5\"}"` returns HTTP 400 with `{"errors":["Promo code SAVE5 has expired."]}`. An order that already has SAVE5 on it is refused the same way on its next quote, update or send, until `promo none` is typed.
28. **Enable it again.** Type `promos enable SAVE5`. Expect `SAVE5 is now active.` Repeat the curl from step 27 with `"quantity":5` (a $25.00 subtotal, so SAVE5 qualifies). It now returns HTTP 200 with `"discount":5.00`. Type `promos` to check both codes show `active`.
29. **Unknown codes and restarts.** Type `promos disable NOPE`. Expect `Promo code NOPE was not found.` A disabled code stays disabled across `docker compose down` and `docker compose up`, because the flag is stored on the `wizpizza-data` volume. Only `docker compose down -v` (step 25) re-enables every code.
30. **The disabled code in the seed.** `seed/menu.json` ships `SUMMER20` (20% off) with `"enabled": false`, and its `version` is 4. Expect `curl http://localhost:8080/promos` to include `{"code":"SUMMER20","active":false}`, and `curl -X POST http://localhost:8080/quotes -H "Content-Type: application/json" -d "{\"lines\":[{\"size\":\"small\",\"quantity\":4,\"toppings\":[]}],\"promoCode\":\"SUMMER20\"}"` to return HTTP 400 with `{"errors":["Promo code SUMMER20 has expired."]}`. To expire or add codes yourself, change `enabled` or add an entry in `seed/menu.json`, then raise `"version"` (a seed is applied only when its version is higher than the stored one, so an edit without a higher version has no effect), then run `docker compose up --build`, because the seed is read when the image is built. A lower version is never applied; `docker compose down -v` removes the stored version and applies the seed again.

## Test it with the web UI (bonus)

The web UI is an optional second front end for the same order service. It does the same things as the command-line builder, in a browser. The CLI is unchanged, and the service is unchanged: the web UI only calls the same HTTP API (ADR-0012). The CLI steps above still apply in full.

### Start it

The web UI is a bonus, built to show that the layers can serve a second user interface on the same API. It is not needed for the CLI steps above.

There are two ways to run it. Option A keeps everything in Docker, so no Node.js packages are installed on your machine. Option B runs the UI on your machine.

**Option A: the web UI in Docker, with the service (no Node.js on your machine)**
1. Run `docker compose --profile web up --build`. This starts two containers: the service and the web UI.
2. Open http://localhost:3000. The web UI's nginx forwards `/api` to the service inside the Docker network.
3. Stop with `Ctrl+C`, then `docker compose --profile web down`.

Option A has **not been fully tested yet**. During development, the author's machine could not pull the base images for the build (Docker Desktop's credential helper refused the pulls). Treat it as unverified until the image builds on your machine.

**Option B: the web UI on your machine, with the service in Docker**
1. Run `docker compose up api`. The service is on http://localhost:8080.
2. In a second terminal, run `cd web`, then `npm install`, then `npm run dev`.
3. Open http://localhost:5173. The dev server forwards `/api` to the service.

Option B needs Node.js 22 or later, and installs Node.js packages on your machine. It is the path the author tested.

To run the web UI's tests, run `cd web` and then `npm test` (Option B needs Node.js for this). Every test file should pass.

### The screens

- **Header:** `WizPizza`.
- **Navigation:** `Order builder` and `Look up order`.
- **Order builder:** Quantity and Size, with an `Add` button. Beside them is the Toppings list: a tick box for each topping, and a `Double` box where the menu allows doubling. Each line has a `Remove line N` button. Below the lines are Subtotal, Tax, Tip and Total. Then a Tip box with `Set tip`, a Promo code box with `Set promo`, and a `Send` button.
- **Look up order:** an Order number box with `Look up`. Once an order is shown: `Edit order`, `Cancel order` and `Advance in kitchen`.

Toppings are ticked, not typed. Tick a topping to put it on the pizza, and tick its `Double` box to double it. Onions has no Double box, because the menu does not allow doubling onions. The ticks clear after each `Add`.

### Walkthrough

Each step says what to do and what to expect. The amounts match the CLI steps.

- **W1. Header and menu.** Open the page. Expect the heading `WizPizza`, the two navigation buttons, and a Size list with `Small`, `Medium` and `Large`.
- **W2. Add a pizza.** Keep Quantity `1`, choose Size `Small`, tick `Pepperoni`, and press `Add`. Expect the line `1 x Small pizza: Pepperoni`, `Subtotal: $5.40`, `Tax: $0.35`, `Tip: $0.00` and `Total: $5.75`.
- **W3. Doubles and a second line.** Set Quantity `2`, Size `Large`, tick `Double Pepperoni` and `Onions`, and press `Add`. Expect a second line for two large pizzas with double pepperoni and onions at $29.76, a Subtotal of $35.16, Tax of $2.29 and Total of $37.45.
- **W4. Remove a line.** Press `Remove line 1`. Expect only the large line to remain, and the totals to change to match.
- **W5. Invalid input.** Each of these is refused, and the order stays as it was:
  - Quantity `two`, press `Add`: expect `Quantity must be a whole number.`
  - Onions cannot be doubled from the screen, because there is no Double box for it. The CLI shows the service's refusal (`Onions cannot be doubled.`) if you type `double:onions`.
- **W6. Tip.** Type `15%` in Tip and press `Set tip`. Expect a Tip line that is 15% of the bill (Subtotal plus Tax), rounded to the cent, with the Total raised by that amount. Type `$2.50` and press `Set tip`: expect `Tip: $2.50`. Type `150%`: expect `Tip percentage cannot be more than 100.` Type `lots`: expect `Tip must be like $2.50, 15%, or none.`
- **W7. Promo codes.** Remove every line. Add `4 small` (Quantity `4`, Size `Small`, no toppings) and press `Add`: expect Total $21.30. Type `ILOVEPIZZA` in Promo code and press `Set promo`. Expect `Discount (ILOVEPIZZA): -$2.00`, `Tax: $1.17` and `Total: $19.17`.
  - Type `SAVE5` and press `Set promo`. Expect `Only one promo code per order. Remove ILOVEPIZZA with 'promo none' first.`
  - Clear the Promo code box and press `Set promo`: the discount line goes away.
  - Put `SAVE5` on an order of only `4 small` ($20.00): expect `Note: SAVE5 is not applied: the order must be over $20.00 before tax.` and no discount.
- **W8. Send.** Press `Send`. Expect `Order sent. Your order number is <id>. Status: Not Started.` where `<id>` is a 32-character code. Press `Send` again, or `Remove line 1`: expect `This order has already been sent as <id>. Use Look up order to change it.` Nothing is changed.
- **W9. Look up and edit.** Press `Look up order`, paste the order number from W8, and press `Look up`. Expect `Status: Not Started` and the order's total. Press `Edit order`: the builder opens with `Editing order <id>. Changes are kept here until you save.` Add `1` `Large` and press `Add`, then `Save changes`. Expect `Order <id> saved.`
- **W10. The kitchen.** Look up the same order and press `Advance in kitchen`: expect `Status: Started`. Press `Edit order`, then `Save changes`: expect `Only orders that have not started can be changed.` Press `Cancel order` on this order: expect `Only orders that have not started can be cancelled.`
- **W11. Cancel and advance.** Send a new order (as in W8), look it up, and press `Cancel order`: expect `Status: Cancelled`. Press `Advance in kitchen`: expect `This order is Cancelled and cannot be advanced.`
- **W12. Resume after a reload.** Add a pizza on the builder, then reload the page. Expect `Loaded your order from an earlier session.` with the same lines and the same total. The order is kept in this browser's local storage.
- **W13. Service stopped.** Stop the service with `docker compose stop api`. In the builder, add a pizza or set a tip: expect `Cannot reach the order service. The total is out of date.` and `Last known total: $...`. Press `Send`: expect `Cannot reach the order service. Send again to retry; the order will not be duplicated.`
  - Start the service again with `docker compose start api`, then reload the page. Expect `This order was not confirmed as sent. Send it now?` Press `Send it now`: expect `Order sent. Your order number is <id>.` The same order is placed once, because the key is kept.

### Stop and reset

- Stop the web UI's dev server (option B) with `Ctrl+C`.
- Stop the containers with `docker compose down`. To remove the orders and the menu data as well, use `docker compose down -v`.
- The draft order in the browser is separate. To clear it, clear the site data for `localhost:3000` (or `localhost:5173`) in the browser's settings.

## Time spent
The session started at 10:50 (PST) on 2026-12-29. The brief allows 3 hours. The times below are the commit timestamps (PST), so they show when each part was committed, not exactly when the work was done.

| Part | Committed by | Time from start |
|---|---|---|
| Plan, ADRs, agent rules (slice 0) | 10:54 | 4 min |
| Slices 1–9 (vertical slices, test first) | 11:51 | 1 h 01 min |
| Promo code expiry (ADR-0013) | 12:31 | 1 h 41 min |
| Web UI (bonus) and merge to `main` | 12:34 | 1 h 44 min |

**Total: 1 h 44 min** from 10:50 to the last commit on `main` (12:34). The plan slices alone took 1 h 01 min, inside the 3-hour brief. The web UI was built in this session but committed only at 12:34, so its build time is included in that total and cannot be separated from the rest.

## Assumptions
- **One restaurant, one service instance.** SQLite is written by one process, and the repository serialises its own access. Several service instances sharing one file would need a different store.
- **Prices and rules come from data.** Sizes, toppings, categories, doubles, the tax rate and promo codes are in `seed/menu.json`. Changing them means a higher seed `version`; existing databases pick it up on start (ADR-0007).
- **Mushrooms are an addition.** The brief did not list them. They are a basic topping that can be doubled, as data in the seed.
- **Doubles** are allowed only on the toppings marked `allowsDouble` in the seed (ADR-0006). Onions cannot be doubled.
- **Money** is US dollars with two decimals. Each shown amount is rounded half-up to the cent (ADR-0003).
- **Tip** is not taxed. A percentage tip is taken from the bill after the discount and tax (ADR-0004).
- **One promo code per order** by contract. Codes ignore case and surrounding spaces. SAVE5 needs a subtotal over $20.00 before tax (ADR-0005).
- **Limits:** 1 to 50 pizzas per order, at most 20 topping portions per pizza. The seed menu cannot reach 20 (the most it allows is 19), so that limit is tested with a custom menu.
- **Idempotency keys are kept for good.** A key is never reused for a different order, and nothing expires it (ADR-0008).
- **Orders are priced again on change.** An edited order uses today's prices and shows a new total, which must be confirmed.
- **Order numbers are random 32-character IDs**, not sequential.
- **No authentication.** Anyone who can reach port 8080 can read, change and advance any order. Fine for a local demo; not for a restaurant on a network.
- **The CLI's saved draft is plain JSON** in the user's home folder. It holds the order and its pending key, and nothing else.
- **The auto-advance timer is off** unless `--auto-advance` is given (ADR-0009).

## Design write-up
**Shape.** Seven projects with dependencies pointing inward (ADR-0001). `Domain` holds the rules and depends on nothing. `Application` holds the use cases and the repository interfaces. `Infrastructure` is SQLite. `Api` is the HTTP surface. `Contracts` is the wire format. `ApiClient` and `Cli` depend only on `Contracts` and the client. The service runs in Docker; the CLI runs on the host (ADR-0010).

**Pricing lives in one place.** Only the service prices an order (ADR-0002). The CLI asks for a quote after every change and shows what comes back. An order is submitted with the total the customer saw; if the price has moved, the service refuses and returns the new quote, so the customer confirms the price they actually pay.

**Money.** `decimal` throughout. Each shown amount (line, discount, tax, tip) is rounded once, and the total is the sum of the shown parts, so the receipt adds up.

**Orders.** A submit carries an `Idempotency-Key`. The key is checked before pricing: the same key with the same contents returns the original order, and the same key with different contents is refused. The key is unique in the database, so two racing requests cannot both store an order (ADR-0008).

**Lifecycle.** An order moves forward one step at a time (Not Started, Started, Ready for Pickup, Delivered). Cancel is possible only before it starts. Every change is a single conditional write on the version it read, so when a cancel and a kitchen advance race, exactly one is written and the other is judged again against the order as it now is.

**Menu.** Read from SQLite on each request, loaded from a versioned seed file. Adding a size, topping, category or promo is data; a new kind of promo rule is code (ADR-0005, ADR-0007). Phase 2 admin endpoints can be added without touching pricing or orders.

**CLI.** Holds the order as the customer builds it and keeps a copy on disk after each change, so a restart can pick it up. An unconfirmed send is offered again with its saved key (ADR-0008).

**Trade-offs taken on purpose.**
- A quote is sent with each change, so every change costs a round trip; when the service is down, the CLI shows the last total marked out of date instead of pricing locally.
- An edited order keeps its original idempotency key. A retry of the original submit returns the order as it is now, not as first sent.
- The kitchen endpoint has no authentication; it stands in for a real kitchen system.

### Invariants
Tested (test names are in the Domain, Infrastructure, Api and Cli test projects):
- Quoted total equals charged total: a changed price is refused with the new quote (`A_changed_price_is_refused_with_409_and_the_new_quote`, `A_change_at_a_price_that_moved_is_refused_with_the_new_quote`).
- Shown amounts add up to the total, and half-cent cases round up (`The_subtotal_is_the_sum_of_the_shown_line_totals`, `Amounts_round_to_cents_half_up`, `The_total_is_always_subtotal_plus_tax_plus_tip`).
- SAVE5 boundary at $20.00 and $20.01 (`SAVE5_does_not_apply_at_exactly_twenty_dollars_and_says_why`, `SAVE5_applies_just_above_twenty_dollars`); a second promo is refused (`A_second_promo_is_refused_until_the_first_is_removed`).
- A new topping is priced from data alone (`MenuEndpointTests`, using the seed that adds anchovies).
- Retried and concurrent submits with one key create one order (`A_retry_with_the_same_key_returns_the_same_order`, `Concurrent_submissions_with_one_key_store_exactly_one_order`).
- Cancel racing the kitchen start: exactly one succeeds (`A_cancel_racing_the_kitchen_start_leaves_exactly_one_change`).
- Status never skips or goes backwards (`The_kitchen_moves_an_order_one_step_at_a_time_and_stops_at_delivered`, `OrderLifecycleTests`).
- Orders survive a restart (`Orders_survive_closing_and_reopening_the_database`, and the restart check in step 16).

Not tested automatically:
- Several service instances on one database file. The gate that serialises writes lives inside one process.
- The auto-advance timer under load, or its timing beyond the tests' tolerance.
- The CLI against a live service. Its commands are tested with a fake service; only some of the manual steps that use a live service were run by hand.
- The Docker volume across `docker compose down -v` (step 25 is manual).
- Idempotency keys expiring. They never do, by design.
- The display formatting of money beyond the two-decimal output.

## Cut list
Not built, by choice:
- **Menu admin endpoints.** The menu is changed through the seed file (phase 2).
- **Authentication and authorisation** for customers and kitchen staff.
- **Payment.** The total is what the customer owes; nothing is charged.
- **Several restaurants, or several customers' accounts.**
- **More than one promo per order.** The contract carries one code; stacking would need a contract change.
- **Expiry of idempotency keys.**
- **A web interface.** The API is ready for one.
- **Several saved drafts in the CLI.** One draft and one pending send are kept.

No slice was dropped from the plan. The cut order in `docs/PLAN.md` (timer, resume, trimmed promos) was not needed.

## AI usage
This was built with Claude Code as a pair agent. The author set the requirements, chose the option in each design question, reviewed the ADRs, and decided when each slice was committed and merged. The agent drafted the ADRs and the README, wrote the tests before the code under the rules in `AGENTS.md`, ran the test suites and the Docker checks, and reported the results. Where a test or a check failed, the cause was fixed and the check was run again. The agent made each commit only when the author asked for it.

The author reviewed the code before each commit. Before each commit the full test suite (all four projects) was run. Each slice followed red, then green: the new tests were run first and failed for the expected reason, then the code was written until they passed. Each slice stopped at green. There was no separate refactoring pass, and `docs/tech-debt.md` was not created, so no deferred refactoring is recorded.

## Fresh clone check
On 2026-12-29 the `docs/write-up` branch (commit `55b3b57`) was cloned into a new folder outside the working copy, and:
- `dotnet build` succeeded with no warnings or errors.
- `dotnet test` passed in all four test projects (Domain, Infrastructure, Api, Cli), with no failures.
- `docker compose up --build` started the service; `GET /menu` returned the seed menu; an order was placed and read back.
- `docker compose down -v` removed the volume. After `up` again the menu was reseeded, and the earlier order returned `Order <id> was not found.` (step 25).

The interactive CLI steps were not repeated from the clone. The CLI was run by hand from the working copy, as described in steps 16 to 23.
