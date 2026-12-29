# The store's design brief

Given by the developer on 1405/09/24, when Phase 11 was split («اگه این پرامپت برات مناسب هستش
برای طراحی ازش استفاده کن … طراحی خیلی برام مهمه»). Every store task (11.0 to 11.7) reads this
file: the brief as given, then how it applies to Yalfan. Where the two differ, the second wins,
and each difference says why.

## How it applies to Yalfan

Proposed 1405/09/24 with the plan of 11.0.

### Taken as written

- Quiet luxury and editorial minimalism: the bag (its leather, stitching, hardware and real size)
  is the hero, never the page's chrome. Hairline borders, generous space, no heavy shadows.
- Fluid type with `clamp()`, tabular figures for prices, no layout shift when a font arrives.
- The editorial rhythm: rows of bags broken by wide lookbook pictures and a collection's story,
  never one long grid of identical cards.
- Every picture in a 4:5 frame fixed before it loads (no layout shift); responsive AVIF and WebP
  with `srcset` and `sizes`; `fetchpriority="high"` on the first picture only; a blurred
  placeholder that fades into the photo.
- A card's second photo on hover (in a hand or on a shoulder, for its size); its colours on the
  card, the photo switching at once.
- A bag's page: a column of its details that stays in view beside a vertical gallery, and a zoom
  close enough to see the stitching.
- Motion on weighted curves (`cubic-bezier(0.22, 1, 0.36, 1)`), `transform` and `opacity` only,
  `prefers-reduced-motion` respected, View Transitions from a card into its page where the
  browser has them.
- Filters in the URL, so a filtered list can be shared and Back returns to it; filters and the
  choice of colour and size in a bottom sheet on a phone; a gallery swiped by the thumb.
- Logical CSS properties only (already a project rule, because fa and ar are right to left and en
  left to right); WCAG 2.1 AA, the keyboard everywhere, the focus kept inside an open drawer.
- The targets: LCP under 1.5 s, CLS 0, INP under 200 ms; the anti-patterns at the end. The LCP on an ordinary 4G; on a
  slow one each page has a limit of its own, with one on its weight, kept by a check (ADR 0089).

### Changed for Yalfan

- **The colours are the brand's, not the brief's** (`#FAF9F6` and `#111111`): the cream of the hang
  tag as the canvas, the olive as the ink and the accent, the thin gold line as the hairline
  accent. Why: the identity comes from the brand's designer (O.12b), and the panel already took
  the olive and the cream (ADR 0029). The brief's restraint stays: few colours, hairlines, no
  shadows.
- **Fonts are free-licensed and served by the store itself**, never from Google Fonts, because
  that loads from a server abroad that a visitor in Iran may not reach, and it delays the first
  paint. A Latin serif has no Persian letters, so Persian and Arabic get their own faces, chosen
  in 11.0 (Vazirmatn, the panel's, for text).
- **Prices are in Rial alone** (ADR 0002 point 9, 1405/09/24), with Persian digits. Whether
  Arabic and English visitors see a price, and in which currency, is asked in 11.1.
- **No cart and no payment until Phase 12**: where a buyer would add a bag or pay, the store says
  «به زودی» (the developer, 1405/09/24). The cart came in 11.7b (1405/10/08, ADR 0098), a page of its own and no drawer; the payment waits for 12.3.
- **Packages:** Next.js and Tailwind v4, as planned (Tailwind is already the panel's). Motion,
  GSAP, Radix, Embla and `nuqs` are each decided in the plan of the task that needs them, and taken
  only where CSS and the browser cannot do it, because each is code from outside (ADR 0059) and
  weight on a mobile connection. A drawer, for example, can be the native `<dialog>` the panel
  already uses (ADR 0030).

- **The bags are fabric, not leather** (the logo says «FABRIC BAGS»): printed cotton and linen,
  suede-like and leather-like bodies, kilim, tile, paisley and flower prints, and a small leather
  label. So the hero is the print, the weave, the stitching and the label. The page around them
  was first drawn nearly colourless; at the developer's word (1405/09/24, «باید روی رنگ امیزی بیشتر
  ... کار انجام بدی») the brand's olive is now laid in large blocks around them
  (`docs/design/store.md`, "B's palettes").

### Not now

- **3D models (glTF):** the workshop has none of its bags.
- **Short videos come later, for certain** (the developer, 1405/09/24: «بعدا ویدئو هم حتما گذاشته
  میشه»): a card and a bag's gallery keep a place for a short silent loop that plays only while it
  is in view, so a video is added without a new layout. The drawings show none, since there is
  none yet; uploading one comes after 11.7 (ADR 0067).
- **The numbers** (50+ models, 300+ variants) are the brief's; the workshop has «many» (Q.10), so
  every page must hold any number.

### References the developer gave

- **kifeshikk.com** (1405/09/24: «این سایت رو زیر نظر بذار که از توش ایده در بیاریم ... خیلی به
  نظرم خوبه»): watched for ideas, never copied. What he singled out: on a bag's page, choosing a
  colour brings that colour's photo up in the gallery, which makes buying easier. Taken into 11.0b,
  and into 11.4b, since it needs each colour of a model to carry its own photos.

### Tools

The developer sent six design tools for the assistant on 1405/09/24, before 11.0b («چون این سایت
برای من خیلی مهمه ظاهرش»), knowing that all of them at once would conflict. Each was read at its
source, and two were taken, the same day at his word («اره نصبشون کن»):

| Tool | Taken? | Why |
|---|---|---|
| `frontend-design`, Anthropic's skill | **Yes**, in `.claude/skills/` | Short, no scripts, no network. Its process (a token plan, a review of the plan against the brief, the build, a critique from screenshots) is the one these drawings follow, and it lets the brief win where they differ. Its list of a generated page's tells caught three in 11.0's drawing (below) |
| `web-design-guidelines`, Vercel's rules | **Yes**, in `.claude/skills/`, used from 11.2 | An audit of built code against about a hundred rules (focus, alternative text, real links, layout shift, keyboard). It reads code, so it starts with the store's code; the rules that differ for Yalfan are in its `SKILL.md` |
| Taste Skill (community) | No | Made for a company's landing page: it picks its own palette, Google Fonts and stock photos, which undo three decisions above (the brand's colours, self-served fonts, the workshop's own photos); it runs a dozen scripts from an outside repository (ADR 0059's caution), and its 1,500 lines would sit in every session |
| DESIGN.md files of known brands (Awesome Design) | No | Other brands' systems; Yalfan's identity is its designer's (O.12b), and references are watched for ideas, never copied. The idea of one file with every token comes in 11.2, as the store's theme |
| Screenshots of pages he likes | Already used | As with kifeshikk.com: the idea is taken, never the page |
| Playwright | Already used | In the workspace: the panel's screenshot tests (ADR 0028), and every drawing is looked at in Chrome at both widths; the store's tests come in 11.3 |

**Only one design skill**, because the two design skills conflict: Taste picks the colours and
fonts, `frontend-design` follows the brief. Both taken skills are copies pinned to a commit, for the
reason packages are (ADR 0059): instructions the session follows must not change unseen. Neither is
for the panel, whose look is settled for a non-technical operator (`docs/design/UI.md`).

**The tells found in 11.0's drawing, and what was done (11.0b):** `frontend-design` lists what
marks a page as generated. Three were choices made in 11.0, not the brief's, and were removed: a
small label above nearly every heading (all capitals, spaced, in English), a middle dot between a
model and its pattern («الوند · شکوفه»), and an arrow after a link's words. Three others stay,
because the brief or the brand chose them: the cream canvas is the hang tag's paper (O.12b), the
hairlines are the brief's, and the numbered steps are a real sequence (cutting, sewing, checking).

## The brief as given

```text
Act as a Principal Frontend Architect and Luxury E-Commerce Creative Technologist.
Design and build a global, ultra-modern, visually captivating e-commerce storefront for a luxury bag brand ([BRAND_NAME]) featuring 50+ distinct bag models (300+ color/material variants).

### Aesthetic & Benchmark Direction
- **Visual Benchmark:** Quiet luxury and editorial minimalism in the tier of Polène, Rimowa, Jacquemus, and Bottega Veneta.
- **Core Goal:** The craftsmanship, leather texture, stitching, hardware, and real-world scale of the bags must be the hero—never cluttered UI chrome.
- **Tech Stack:** Next.js (App Router), TypeScript, Tailwind CSS v4 (with CSS Design Tokens), Motion (Framer Motion) / GSAP, Radix UI (for accessible headless primitives), Embla Carousel, and URL-synced state (`nuqs`).

### Mandatory Frontend Techniques & Architecture

#### 1. Visual System, Editorial Layout & Typography
- **Color & Surface:** Warm neutral canvas (`#FAF9F6` / `#FFFFFF`), deep charcoal ink (`#111111`), subtle `1px` hairline borders (`rgba(0,0,0,0.08)`), generous whitespace, and zero heavy drop shadows.
- **Fluid Typography:** Use Variable Fonts pairing an editorial display serif with a crisp geometric sans-serif. Scale headings smoothly across viewports with CSS `clamp()`, enforce `tabular-nums` for all prices, and prevent font-flash layout shifts.
- **Editorial Grid Rhythm:** Never render 50+ identical cards in a monotonous grid. Break visual fatigue by interleaving standard 4-column desktop (2-column mobile) product rows with 2-column or full-bleed editorial lookbook imagery and collection stories.

#### 2. High-Craft Media Pipeline (Zero CLS)
- **Strict Aspect Ratios:** Lock every product card and gallery container to a fixed `aspect-[4/5]` ratio prior to image hydration to guarantee `CLS = 0`.
- **Retina-Sharp Delivery:** Serve responsive `AVIF`/`WebP` images with accurate `srcset` and `sizes` for 2x/3x displays. Apply `fetchpriority="high"` strictly to above-the-fold LCP hero media.
- **Progressive Reveal:** Replace generic gray loading skeletons with BlurHash/LQIP placeholders fading cleanly into the high-res image via smooth opacity crossfade.
- **Tactile Product Cards:**
  - **Hover Swap:** Seamlessly crossfade from a clean studio packshot to an on-model lifestyle shot (to communicate true bag scale) or interior view on pointer hover.
  - **Instant Inline Swatches:** Display color/material swatches directly on each card. Prefetch the target variant image on swatch hover/focus so switching colors happens with zero perceptible latency.
  - **Viewport-Aware Micro-Videos:** Support silent looping 3–5s motion clips (`autoplay muted loop playsinline`, MP4/WebM) controlled by `IntersectionObserver` so videos play only while visible in the viewport.
- **Product Detail Page (PDP):** Desktop sticky product specification column paired with a vertical editorial gallery stack, deep high-resolution Pan & Zoom for inspecting stitching/grain, and optional lazy-loaded Draco-compressed `glTF` 3D inspection for flagship models.

#### 3. Motion Choreography & Physics
- **Refined Easing:** Never use `linear` or default CSS transitions. Use weighted luxury easing curves (e.g., `cubic-bezier(0.22, 1, 0.36, 1)`) or subtly damped spring physics for drawers, mega-menus, and hover reveals.
- **60fps GPU Discipline:** Animate exclusively `transform` and `opacity` to prevent layout thrashing and keep mobile frame rates smooth.
- **Shared-Element Continuity:** Leverage the View Transitions API where supported to smoothly transition clicked catalog bag imagery into the PDP hero.
- **Motion Accessibility:** Globally respect `@media (prefers-reduced-motion: reduce)`.

#### 4. Frictionless Catalog UX (50+ Models)
- **URL-Synced Filtering:** Mirror all filters (bag type, leather/material, color, size, price range, sort order) in URL search params so filtered views are shareable and browser Back-button navigation restores exact state and scroll position.
- **Quick Add & Slide-Over Cart:** Allow instant color/size selection via a clean Quick-Add reveal on cards and open a slide-over Cart Drawer without full-page reloads.
- **Mobile-First Ergonomics:** Implement natural-friction touch swipe galleries (Embla Carousel) and thumb-reachable Bottom Sheet drawers for filters and variant selectors.

#### 5. Global Standards, Accessibility & Core Web Vitals
- **Internationalization (i18n):** Write layout styles exclusively using CSS Logical Properties (`margin-inline`, `padding-block`, `inset-inline-start`) for effortless LTR/RTL support, and format currencies with `Intl.NumberFormat`.
- **Accessibility (WCAG 2.1 AA):** Enforce full keyboard navigation, focus trapping inside drawers/modals, semantic landmarks, and proper ARIA labeling via Radix UI.
- **Performance Guardrails:** Target `LCP < 1.5s`, `CLS = 0`, and `INP < 200ms`. Dynamically import heavy client modules (Pan & Zoom engine, 3D viewer, checkout widgets).

### Strict Anti-Patterns (Do NOT Include)
- No generic Bootstrap-style cards, heavy box shadows, neon gradients, or cluttered promotional badges.
- No bouncy/cartoonish animations or full-screen blocking popups.
- No unoptimized multi-megabyte images or client-side fetching waterfalls.

### Current Task
[INSERT YOUR SPECIFIC TASK HERE — e.g., "Build the complete Collection Catalog page with Editorial Grid, URL-synced filters, Hover-Swap cards, Inline Swatches with hover preloading, and a Slide-Over Cart Drawer."]
```
