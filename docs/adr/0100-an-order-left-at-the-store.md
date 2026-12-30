# ADR 0100 — An order left at the store: every price, the post and the address copied onto it, refused at a total the buyer was not shown, one order to one form; read by him alone; his details out of the audit, which names him by his id; what the post costs in two fields of the panel, and the store's own sentence of it

- Status: accepted
- Date: 2026-12-30 (1405/10/09)
- Written in: roadmap task 12.2
- Builds on: ADR 0002 (Rial), ADR 0046 (a door for each), ADR 0060 (the store's catalog), ADR 0079 (a model's price), ADR 0095 (the workshop's texts
  and the shipping), ADR 0098 (the cart), ADR 0099 (the customer)

## Context

A buyer had a cart and a login, and nothing to do with them. How a bag is bought was settled with the developer in 11.7b's plan (docs/ROADMAP.md,
Phase 12). This is the order itself: where it goes, for whom, by what, and what it comes to. It was **split in its plan** into three: this one,
leaving an order and reading it; 12.2e, the panel's «سفارش‌های فروشگاه»; 12.2f, taking a buyer's details off when he asks.

## Decision

### The order

1. **One `SalesOrder` with a channel** (docs/ARCHITECTURE.md 7.4), `StoreRetail` for now, which 8.2 and 12.3 grow, and not an order of the store's own: a sale is
   counted once, whatever way it came. Its states are «تازه», «قطعی», «فرستاده شد» and «لغو شد»; it is left new, and 12.2e moves it.
2. **What was sold is copied onto it**: each bag's name, size, code and price, what the post cost, and the address. What it comes to is added up each time and never
   kept. The two rows it points at, the bag and its size, are for its photo and, later, the stock.
3. **The database holds that as well**: a trigger refuses any change of an order's number, owner, time, way of sending and post, and any change of a bag of it; none is
   deleted. A bag added to an order by hand it does not refuse, and nothing in the program does that: 12.2e and 8.2 keep it so. What may change is where it stands, and the person's own details, for 12.2f.
4. **Numbers from 1001**, from a sequence. Not 1: production's orders are counted from there, and the office reads both.
5. **It holds no bag back.** Nobody knows what is in stock until finished bags are counted (6.6): two buyers may order the last one, and the workshop, which calls each
   about the payment, tells the second. After the gateway this is asked again (12.2d, 12.3).

### What it is refused for

6. **A total the buyer was not shown.** The form carries what its page said the bags and the post cost, and the API reads both again: with another figure
   nothing is saved, and the page shows the new total and asks again. So nobody buys at a price he has not seen, and nobody writes his own.
7. **A bag the store does not sell at this moment**: sold out, with no price, off the store, or in a size the model has not. It leaves the order, the page says so,
   and it stays in the cart with why. The API reads the store's own shelf (`StoreShelf`), so what can be bought is exactly what can be seen.
8. **After either, the store reads its catalog again at once** (`renewNow`), not from its copy of up to a minute, or the page would show the same old
   total beside the words «it has changed».
9. **The eleventh order of one customer in a day.** Each needs a phone that got a code, so ten are more than anybody buys, and few enough to be read when somebody plays.

### One form, one order

10. **The form has a key of its own**, made with the page, and the database takes one order of each customer with it: the button pressed twice, or a slow line tried again, opens the
    order there already is, even when a price has changed since. **An answer lost on the way is said to be that**, «معلوم نشد سفارش ثبت شد یا نه», and to press again. If he puts
    something right before he does, his order is there without it: the API says so (`sentOtherwise`) and the order's page tells him to look it over and to call (found by the
    review). It is not changed for him: the workshop may have begun on it.
11. **The form carries the bags it showed**, not the cart of that moment: another page of his may have changed it, and he buys what he was looking at. What was bought leaves the cart.
12. **What this does not stop**: an answer lost on the way and the page then loaded again is a new form, so a second order may be left. The cart is not emptied until the answer
    comes, so it can be sent again; the workshop sees two alike and asks. Refusing two alike would refuse whoever does want two.

### Whose it is

13. **Read by his session and its number together**: another's order answers as one there is not. `POST` and `GET /customer/orders`, behind the customer's door and never
    forwarded by a proxy (ADR 0099 points 9 to 11).
14. **The audit names who left it, by his id** (`audit_entries.customer_id`, the doer `Customer`), and has the order's prices and bags. **His name, the receiver's name and
    number, the address and the card's words are kept out of it** (`IsAuditRedacted`), since nothing is ever taken out of the audit and the privacy page promises they can be.
15. **His number is not copied onto the order**: it is his, and read from him.

### What the post costs

16. **Two fields in the panel, on «فروشگاه»**: the cost, and the purchase it is free from, which may be empty for never (the developer agreed, 1405/10/09). One row,
    `post_charges`, begun with his two amounts, 2,000,000 and 60,000,000 Rial. Every role may change them, as a model's price (ADR 0079), and a save over another's is
    refused by its revision. **It cannot be nothing**: a post free for every purchase is not asked for by anyone, and the day it is, the sentence changes with it.
17. **The store writes the sentence itself**, under the workshop's own text on delivery, on a bag's page and in the terms: what a buyer reads and what he is asked for
    come from one place, so they never differ. The migration takes the sentence out of the workshop's text where it stands word for word; a text they have put in
    other words stays, and has to be put right by hand.
18. **On the Persian pages alone**: nothing is sold on the others.
19. **By Tipax or the freight company nothing is added**, and the page says that it is paid on receipt. **A gift goes by the post alone** (settled in 11.7b): whoever gets a gift
    must not be asked for money.

### The page

20. **One page, `/fa/checkout`, in the cart's layout**: after the code, for whom, where, by what, and the workshop's label with the total and the one button. Four fields must be
    filled; the unit and the postal code may be left out. «برای کس دیگری است» and «هدیه است» each open what belongs to them.
21. **It works with no script**, as the cart and the login do: what a switch opens, and the total that changes with the way of sending, are drawn whole and shown by CSS alone. What is wrong
    is said under each field, all at once, and what was typed stays.
22. **It says that no money is given now**: the workshop calls about the payment, and the bag is sent after it. When the gateway comes, the same button pays (12.3).
23. **The order's own page, `/fa/orders/1024`**, says what happens next, what was bought and where it goes, and is what the buyer comes to after leaving it. Logged out, it asks for his number.
24. **The cart's button stays «تماس با ما» until 12.2e**, and then becomes «تکمیل خرید»: an order nobody in the workshop can see is worse than none. It does not wait for the gateway
    as ADR 0098 point 14 had it, because the gateway waits for eNamad and eNamad for a site that can be ordered from. Until then the page is reached by its address.

## Consequences

- Three tables, `sales_orders`, `sales_order_lines` and `post_charges`, a sequence, and one empty column in `audit_entries`.
- The API can tell a customer's doing from the system's in the audit; ADR 0099 left that open.
- The privacy page says in three languages what an order keeps, the receiver's name and number and the card's words with it. **The terms' «سفارش» changes in 12.2e**, with the
  button: until then an order is left by phone, and that is what they say.
- The workshop has two amounts to keep and one sentence less to write.

## Not decided here

- Taking a buyer's details off, and how long a number that never logged in is kept: 12.2f, before the site is public.
- **A number that went to another person**: whoever logs in with it reads the orders left with it, name and address and all, since the number is all the store knows a
  buyer by. An operator gives an unused number away after months, so a limit in time on what an old order still shows would close it. Settled in 12.2f, before the store is
  public (found by the review).
- A list of his orders and his saved address: 12.1b. An SMS to the workshop for each order: 12.2b. One to the buyer: 12.4.
- Whether a session that ends while the form is being filled should keep what was typed: it does not. It ends thirty days after the login, so nearly nobody meets it.
