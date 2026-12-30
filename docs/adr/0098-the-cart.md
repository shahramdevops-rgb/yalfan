# ADR 0098 — The cart: one cookie of the visitor's own, codes and counts alone, open to anyone with no number asked; on the Persian pages alone; a bag «تمام شد» stays in the store and out of the cart; until a bag is paid for in the store it ends in the way to the workshop

- Status: accepted
- Date: 2026-12-29 (1405/10/08)
- Written in: roadmap task 11.7b
- Builds on: ADR 0060 (the store's API), ADR 0062 (its server and the policy of each page), ADR 0066 (a bag's page), ADR 0079 (the
  price), ADR 0097 (the privacy page)

## Context

The store said «به زودی» where a bag would be bought. eNamad's guides want something that can be ordered online, and the plan of
11.7b settled the whole way of buying with the developer (docs/ROADMAP.md, Phase 12): the cart first, open to anyone; a mobile and a
code only when the buyer goes on to pay; then where it goes; the payment last. This is the first part. The store does not know what is
in stock until finished bags are counted (6.6), so the workshop needs a way to say that a bag is gone.

## Decision

### Where the cart is kept

1. **In one cookie, `cart`, in the visitor's browser, and nowhere else.** No table and no row for a visitor nobody knows: most carts are left,
   and a table of them would be ours to clean and to guard. The order (12.2) is the first thing the workshop's database hears of.
   A cookie and not the browser's own storage, because the store's server draws the page: the number on the header, the cart and its
   total come whole with the page, with no script and no flash of an empty cart.
2. **Codes and counts alone**: `109-2-{size's id}_1.108-1_2`. The name, the photo, the price and whether it is sold out are read from the
   catalog each time the cart is shown, so nothing in it can be old, and nothing a visitor writes in his own cookie can change a price.
   The size is kept by its id and not by its place among the sizes, as an address does: a cart lives for weeks, and places change.
3. **30 days after its last change**, `HttpOnly`, `SameSite=Lax`, `Secure` wherever the visitor came by https, and taken away with the last bag.
   No script reads it. The privacy page says all of it. What cannot be read in it is left out, never an error.
4. **At most 30 different bags and 99 of each**, so the cookie stays under the 4 KB every browser keeps. A 31st bag is refused in words, on
   the page where it would be put in.

### How it is changed

5. **By three Server Actions of Next.js** (`src/cart/actions.ts`): put in, how many, take out. Each is a form's own `action`, so all three
   work with no script; with one, the page stays where it is and only what changed is drawn. No route of our own to write and to guard:
   Next.js takes a form only from the store's own address (it compares `Origin` with the host the proxy says). **So the store's
   `Referrer-Policy` is `same-origin`**, where the panel's stays `no-referrer`: under that one a browser sends a form with `Origin: null`,
   and every form of the cart was answered with an error to a visitor whose scripts do not run, or have not yet (found by the review;
   seen here, 500, before it was changed). Another site is told as little by both. The stack's check empties a cart through Caddy
   with the page's scripts and without any. A body is 10 KB at most.
6. **A bag is put in only as the store sells it now**: the action reads the catalog and refuses one sold out, with no price, gone, or in a size
   the model has not, whatever the form says.
7. **A line that breaks is said beside the button**, not by the error page. **A page left open since before a release** asks for a form the new
   server does not know; it is loaded again, and the second press works.

### What the visitor sees

8. **On a bag's page one main button, «افزودن به سبد», in the box that said «به زودی»**; once the bag is in, the same button is «دیدن سبد», since that
   is the next step. How many is chosen in the cart, not here: one control less, and few buy two of the same bag.
9. **The box stays at the foot of the screen** while the choices above it are read, on a phone and a computer. docs/design/store.md had refused such
   a bar «until there is something to buy». **On a phone the price is in the box**, not under the name: the box lay over it as the page
   opened, which the pictures showed.
10. **The header's last sign is the cart**, a tote and not a supermarket's trolley, with how many bags are in it.
11. **The cart shows each bag with its photo, code, size, price, how many, and «برداشتن»**, which asks nothing first, since a bag is put back as easily.
    A bag that cannot be bought any more stays in its place, faint, says why, and is not in the total.
12. **A price that changed since is not announced**: the cart always shows today's, and the price that counts is the one copied onto the order
    (12.2), which is after it.
13. **The total is without the shipping, and says so**, with the way to the terms, where the workshop's own text has the amounts.
14. **It ends in «تماس با ما»** with the bags' codes in sight, until the payment is there. The developer asked on seeing it (1405/10/08) for «تکمیل خرید»
    in its place, with a page where everything is typed, then: «دکمه تماس با ما رو بذار همونجوری بمونه … بعداً که درگاه اضافه کردیم وصلش می‌کنیم به جای
    این». So the button and its page come together (12.1 to 12.3): a button to buy that does nothing reads as broken. *Agreed again in 12.2's
    plan (1405/10/09): it changes with 12.2e, once the panel shows the orders, and not with the payment (ADR 0100 point 24).*
15. **Its page is kept from search engines** (`noindex`, in no sitemap): each visitor's own.

### Persian pages alone

16. **Arabic and English have no cart**: the workshop sends none abroad through the store, and no price is shown there (ADR 0060 point 15). A bag's
    page there says how it is ordered, with its code. `/ar/cart` and `/en/cart`, which the language switch of a Persian cart leads to,
    go on to that language's contact page. The cart stays in the browser, for whoever comes back.

### «تمام شد»

17. **A switch on each bag in the panel** (`ProductPattern.IsSoldOut`, off for a new one), beside the bag's name on the model's page, for whoever may
    change the bag. **The bag stays in the store**, says «تمام شد» in place of its price on its card, is a faint square with a line through it on
    its page, and leads to the workshop there, to ask whether it is sewn again. Hiding it instead was refused: a link sent to someone, or a search
    engine's, would open nothing.
18. **Every language sees it**, since it is so for a foreign buyer too. A search engine is told «sold out» only when every bag of the model is.
19. **It is a word of the workshop's and no count.** When finished bags are counted (6.6, 12.2d) the count says it, and whether the switch stays is asked
    then. It is in the audit and in the model's history like the bag's other changes.

## Consequences

- One column, `is_sold_out`, false for every bag there is; the store's API has `isSoldOut` on each bag, in both documents.
- The privacy page and the terms changed with it, as ADR 0097 point 4 asks.
- The store's pages send no more code than their limit (ADR 0089): 231 to 236 KB of 260.
- A cart cannot be seen from another of the visitor's devices, nor counted by the workshop. Accepted: the first needs an account, the
  second a table.

## Not decided here

- The order and the shipping's amounts in the total: done in 12.2 (ADR 0100). The login: done in 12.1 (ADR 0099).
- A reminder of a cart left: nobody asked for it, and it needs the visitor's number.
