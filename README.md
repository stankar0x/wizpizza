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

## Run and test it manually
_This section is written for someone who has never seen the project. Each step gives the exact command and the result to expect. Sections are filled in as each task is built; task 9 walks through the whole thing from a fresh clone._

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
8. **Service stopped.** Stop the service (step 24), then type `show`. Expect `Cannot reach the order service at http://localhost:8080/. The total is out of date.` and the last known total (`Last known total: ...`). Start the service again to continue.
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
24. **Stop the service.** In the first terminal press `Ctrl+C`, then run `docker compose down`. The menu data and orders stay on the `wizpizza-data` volume.

_Steps for resetting the data are added by task 9._

## Assumptions
_Filled in as decisions are made. See the ADRs for detail._

## Design write-up
_Written in task 9._

## Cut list
_Written in task 9._

## AI usage
_Written in task 9._
