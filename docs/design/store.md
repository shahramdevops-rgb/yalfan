# The store's look: the prototype and the owner's choice

Task 11.0 (docs/ROADMAP.md). Before any store page is built, the home and a list of bags were
drawn as a clickable prototype in three variants and shown to the owner, because changing a
drawing takes minutes and changing a built page takes hours (as for the daily flows, 2.0). The
brief is the developer's, `docs/design/store-brief.md`, with how it applies to Yalfan. Built
1405/09/24. **The developer chose variant B the same day, for now, and asked for more colour**;
B was redrawn in three palettes, and **he chose olive**, the brand's own. The page now holds only
B in olive; the variants and palettes not chosen are in git, and the last commit that has them is
`c607281`. Task 11.0b draws a bag's page in this look; 11.3 and 11.3b build to both drawings.

## The files

- `docs/design/prototypes/store.html`: the page, its code and its made-up data.
- `docs/design/prototypes/store/img/`: 20 photos of the workshop's own bags, WebP, 2.3 MB, not
  committed (below).
- `docs/design/prototypes/store/fonts/`: the two typefaces, each with its licence (OFL).
- `docs/design/prototypes/store-photos.mjs`: makes the photos from the developer's originals.
- `docs/design/prototypes/store-bundle.mjs`: makes the one file sent to the owner.

**The photos and fonts sit beside the page, not inside it** (unlike `flows.html`, whose font is
embedded), because 2.6 MB of base64 in the page would make every change to it a diff nobody can
read. The bundle puts them back into one file for the owner's phone:
`node docs/design/prototypes/store-bundle.mjs` (from the repository root) writes
`artifacts/store-prototype.html`, about 3.4 MB, which opens offline with no server and is sent in
a messenger. It is not committed (`artifacts/` is ignored); make it again after any change.

**To look at it on the computer, open the bundle.** Chrome refuses fonts to a page opened
straight from the disk (`file://`), so `store.html` itself needs a local server to show its
typefaces.

**The photos** are the developer's (1405/09/24), kept in `artifacts/photos`. `store-photos.mjs`
re-encodes each as WebP in the installed Chrome, which drops the camera's metadata, cuts single
bags out of the group photos and prints each photo's average colour, shown in its place until it
arrives (the page's `IMG` table). Run it from the repository root when a photo is added or a crop
changes. **Neither the originals nor the WebP files are committed** (`.gitignore`), because the
repository is public, the photos show people, and a commit cannot be taken back from its history;
the store's own photos come through the panel (11.4b), not git. A checkout without them shows
each photo's average colour in its place.

**The typefaces** are served by the page, never by Google Fonts (the brief, "Changed for Yalfan"):
Vazirmatn for Persian and Arabic text (from the workspace's `@fontsource-variable/vazirmatn`), and
Cormorant Garamond for the Latin wordmark and English headings, Fontsource 5.3.0, published more
than two weeks before (ADR 0059's rule for packages, kept here though it is copied, not
installed). Variant C's Noto Naskh Arabic went with C.

**The colours are the brand's**, the panel's cream and olive (ADR 0029) with the hang tag's thin
gold line (O.12b), not the brief's off-white and black; the olive is laid in large blocks
(below, "B's palettes").

**The data is made up**: seven models named after places in Hamedan (Alvand, Ganjnameh, Simin,
Bu-Ali, Ekbatan, Ali-Sadr, Lalejin) carry fourteen bags, one per pattern; prices are round Rial
figures with no words line (ADR 0002 point 9). The groups are the workshop's three shapes: hand
bags, shoulder bags (flap and round) and backpacks. Every name, price and line of text is a
placeholder.

**What it holds**: the home and the list of every bag, with filters by group, pattern and colour,
search and sort, kept in the address (the brief), each at a computer's and a phone's width, in
Persian, Arabic and English. Persian shows Persian digits, Arabic the Arabic-Indic ones (as in
Iraq and the Gulf), English Latin ones. Arabic and English show «السعر عند الطلب» /
«Price on request» in place of the price, so the owner sees both; whether foreign buyers see a
price is an open question of 11.1. A bag's page and the workshop's story are not drawn yet
(11.0b): clicking them says so. There is no cart, so «به زودی» comes with a bag's page.

**Room for videos**: the developer will add short videos of the bags later (1405/09/24), so a
card's second picture and a bag's gallery are where a silent loop will go.

The dark bar at the top belongs to the prototype, not to the store: it switches the page and the
phone frame («نمای گوشی» on a computer), and folds away («جمع کردن نوار»).

To change it: edit `store.html`. Its state is in the address after `#` (page, language, filters),
so a link opens one exact view.

## The three variants drawn (B chosen)

| Variant | Its idea | The home | The list |
|---|---|---|---|
| A, «گالری» | Large photos and large type; the quietest | Full-width photo, the three groups, the newest four models, photos between rows, the story | Filters behind one button, in a side sheet (a bottom sheet on a phone) |
| B, «کاتالوگ آرام» | Every bag from the first screen, for one who knows what he wants and for wholesale | No large photo: a band in the store's colour (the headline, the groups, the prints as circles), then all the bags with two collections among them, the workshop's three steps on the tint, the footer in the colour | Its title on the tint; groups, patterns (each chip with its print) and colours always in view |
| C, «کارگاه» | The workshop and its prints first; the olive stronger, headings in Naskh | Half photo, half olive headline, the patterns as circles, the work from cutting to checking | The patterns' circles are the filter; three large columns |

In A and C a card is one model, its patterns as small circles under it; in B a card is one
pattern of one model, so the list shows every bag. In all three, on a computer, a card shows the
bag's second photo under the pointer where it has one.

## B's palettes

Asked by the developer with his choice (1405/09/24: «باید روی رنگ امیزی بیشتر و بهتر شدن سایت کار
انجام بدی»). The first look kept colour to hairlines, so the page read as cream and black; now
the colour is laid in large blocks (the band at the top, the collections' panels, the footer),
with a lighter tint behind the workshop and the list's title, and in the small things (a chosen
chip, a price, the line under a link). The prints bring the rest: every pattern's chip carries a
circle of its print. Each palette sets the same roles, so the store's code is the same for each.

| Palette | Its colour | Why it is offered |
|---|---|---|
| Olive (زیتونی) | The brand's olive, `#3c4829`, tint `#e8e6d3` | The identity the graphic designer gave (O.12b), only used boldly |
| Pomegranate (اناری) | The kilims' red, `#7a2620`, tint `#f1e1d8` | Warmer; olive and madder red are the carpets' own pair |
| Turquoise (فیروزه‌ای) | The tiles' deep turquoise, `#1d5052`, tint `#dde8e3` | Cooler and calmer, close to the tile prints |

The light text on each colour is 7.8 to 8.5 to 1, and the quiet line at least 5 to 1 on the
canvas and on the tint (WCAG AA). Pomegranate and turquoise are a colour beside the brand, not
the brand's own, so the graphic designer would have had to see either before the store was
built (O.12b). **Olive was chosen** (the developer, 1405/09/24: «زیتونی رو بذار»), so the store
stays in the brand's own colours.

## The answers (the developer, 1405/09/24)

- **Variant B, for now** («فعلا ارام رو بذار»), with more colour (the palettes above), in olive
  («زیتونی رو بذار»). A, C and the other two palettes were then removed from the page, as for the
  daily flows (`flows.md`); the last commit that has them is `c607281`.
- **The model names are the workshop's own**: the developer sends them, and there are many
  models («مدل ها زیاد هستن همه رو بهت میگم»); the made-up names stay until then.
- **The words are written by the developer and the workshop themselves** («همه رو خودمون
  مینوسیم»), not by a copywriter; the drawings' sentences are placeholders until then.
- **The workshop puts everything in itself**, through the panel: a new model, its price, its
  photos and the rest («خودشون همش بتونن قیمت و ... مدل جدید و عکس ها و... همه رو اپلود کنن»).
  Recorded under Phase 11 in docs/ROADMAP.md, for 11.4b and 11.5.

Still open: one card per model with its patterns as circles (A, C) or one card per pattern (B, as
chosen for now), and whether the three groups (hand, shoulder, backpack) are the workshop's own.

## The choice

Variant B, «کاتالوگ آرام», for now, in olive (the developer, 1405/09/24).
