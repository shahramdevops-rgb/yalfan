import type { Page } from '@playwright/test';
import { toLatinDigits } from '@yalfan/shared/format/digits';
import type { components } from '../src/shared/api/schema';
import * as sample from './sample';

type Schemas = components['schemas'];

/** The three counts a delivery or a correction sends (ADR 0035). */
interface DeliveryCounts {
  accepted: number;
  rework: number;
  rejected: number;
}

interface Answer {
  status?: number;
  body?: unknown;
}

/** `body` is what a write sent, read as JSON; null for a read. */
type Handler = (match: RegExpExecArray, query: URLSearchParams, body: unknown) => Answer;

/** What the API answers to a record it does not have: a ProblemDetails with its code (ADR 0011). */
const notFound = (code: string): Answer => ({ status: 404, body: { code } });

const pageSize = 20;

/** A detailed order by its id, or the API's answer that there is none. */
const withOrder = (id: string | undefined, answer: (order: Schemas['ProductionOrderDetails']) => Answer): Answer => {
  const found = sample.orders.find((each) => each.id === id);
  return found ? answer(found) : notFound('production.order_not_found');
};

/** A material's stock: the lining's rows, and none of any other's. */
const withStock = (id: string | undefined, answer: (stock: Schemas['MaterialStockDetails']) => Answer): Answer => {
  const found = sample.materialList.find((each) => each.id === id);
  return found
    ? answer(found.id === sample.stock.materialId ? sample.stock : sample.emptyStock(found.id, found.unit))
    : notFound('inventory.material_not_found');
};

/** One page of a list as the API pages it: twenty rows, the page asked for by `?page=`. */
const paged = <T>(items: T[], query: URLSearchParams) => {
  const page = Math.max(1, Number(query.get('page')) || 1);
  return { items: items.slice((page - 1) * pageSize, page * pageSize), totalCount: items.length, page, pageSize };
};

/** The models a search finds, as the API finds them: by part of the name, or by the number. */
const matching = (models: typeof sample.modelList, search: string | null) =>
  search ? models.filter((model) => model.name.includes(search) || String(model.number) === search) : models;

/** «stageId=…» narrows the contractors to those who do one kind of work (a move, 2.9c). */
const ofStage = (items: typeof sample.contractorList, query: URLSearchParams) => {
  const stage = query.get('stageId');
  return stage ? items.filter((item) => item.stages.some((each) => each.id === stage)) : items;
};

/**
 * The messages sent as the API finds them (ADR 0055 point 7): of one group, and by part of the name
 * of whoever got them or part of the number.
 */
const sentSmsFound = (query: URLSearchParams) => {
  const group = query.get('group');
  const search = query.get('search') ?? '';
  const digits = toLatinDigits(search);
  const byNumber = /^\d+$/.test(digits);
  return sample.sentSms.filter(
    (sms) =>
      (!group || sms.group === group) &&
      (!search || sms.recipient?.includes(search) || (byNumber && sms.mobileNumber.includes(digits))),
  );
};

/** «isActive=true» is how a list asks for the active people only (ADR 0025). */
const activeOnly = <T extends { isActive: boolean }>(items: T[], query: URLSearchParams) =>
  query.get('isActive') === 'true' ? items.filter((item) => item.isActive) : items;

function routes(signedIn: boolean): [method: string, path: RegExp, handler: Handler][] {
  const uuid = '([0-9a-f-]{36})';

  // The work orders as this page's own saves left them: the page that says what was recorded reads
  // its work order again, so the delivery must still be on it. Everything else keeps nothing.
  const workOrders = new Map([sample.issuedWorkOrder, sample.workOrder].map((each) => [each.id, each]));
  const getWorkOrder = (id: string | undefined): Answer => {
    const found = workOrders.get(id ?? '');
    return found ? { body: found } : notFound('production.work_order_not_found');
  };
  const changeWorkOrder = (
    id: string | undefined,
    change: (workOrder: Schemas['WorkOrderDetails']) => Schemas['WorkOrderDetails'],
  ): Answer => {
    const found = workOrders.get(id ?? '');
    if (found) {
      workOrders.set(found.id, change(found));
    }

    return getWorkOrder(id);
  };

  // His account, as this page's own entries left it.
  let account = sample.account;

  // The model's switch and its bags in the store (ADR 0067, 11.4i), as this page's own changes left them.
  let model = sample.model;
  let fabrics = sample.fabrics;
  let prints = sample.prints;
  let patterns = sample.patterns;
  let photosMade = 0;
  const ofPattern = (
    patternId: string | undefined,
    change: (pattern: Schemas['PatternDetails']) => Schemas['PatternDetails'],
  ) =>
    (patterns = patterns
      .map((each) => (each.id === patternId ? change(each) : each))
      .filter((each) => each.photos.length > 0));
  const ofModel = (id: string | undefined, answer: () => unknown): Answer =>
    id === model.id ? { body: answer() } : notFound('catalog.product_not_found');

  // The store's first page (ADR 0087), as this page's own changes left it.
  let storePage = sample.storePage;
  let pagePhotosMade = 0;
  const changeStorePage = (
    change: (
      photo: Schemas['PhotoDetails'] | null,
      place: string,
      categoryId?: string,
    ) => Schemas['PhotoDetails'] | null,
  ): Answer => ({
    body: (storePage = {
      top: change(storePage.top, 'top'),
      // A group switched off is listed only while it has a photo to take off, as the API does.
      groups: storePage.groups
        .map((group) => ({ ...group, photo: change(group.photo, 'group', group.categoryId) }))
        .filter((group) => group.isActive || group.photo),
      cutting: change(storePage.cutting, 'cutting'),
      sewing: change(storePage.sewing, 'sewing'),
      checking: change(storePage.checking, 'checking'),
      notes: storePage.notes,
      post: storePage.post,
    }),
  });

  // The SMS groups as this page's own turns left them.
  let smsGroups = sample.smsGroups;

  // The workshop's own accounts (ADR 0093), as this page's own rows and changes left them: a page reads its rows again
  // after each save. A row sent with another number than the last one's is refused, as the API refuses it.
  let money = sample.moneyAccounts;
  const ofMoney = (id: string | undefined, answer: (account: sample.SampleMoneyAccount) => Answer): Answer => {
    const found = money.find((each) => each.id === id);
    return found ? answer(found) : notFound('money_account.not_found');
  };
  const changeMoney = (id: string | undefined, change: () => sample.SampleMoneyAccount[]): Answer =>
    ofMoney(id, () => {
      money = change();
      return ofMoney(id, (account) => ({ body: sample.moneyDetails(account) }));
    });
  const writeMoney = (id: string | undefined, body: unknown, change: () => sample.SampleMoneyAccount[]): Answer =>
    ofMoney(id, (account) =>
      (body as { revision: number }).revision === sample.moneyDetails(account).revision
        ? changeMoney(id, change)
        : { status: 409, body: { code: 'money_account.changed' } },
    );

  // What its money goes on (7.3, ADR 0096), as this page's own additions and changes left them.
  let expenseCategories = sample.expenseCategories;
  const isNameTaken = (name: string, id?: string) =>
    expenseCategories.some((each) => each.name === name && each.id !== id);
  const nameTaken: Answer = { status: 409, body: { code: 'expense_category.name_taken' } };
  const changeExpenseCategory = (
    id: string | undefined,
    change: Partial<Schemas['ExpenseCategoryDetails']>,
  ): Answer => {
    expenseCategories = expenseCategories.map((each) => (each.id === id ? { ...each, ...change } : each));
    const found = expenseCategories.find((each) => each.id === id);
    return found ? { body: found } : notFound('expense_category.not_found');
  };

  return [
    [
      'POST',
      /^\/panel\/auth\/refresh$/,
      () => (signedIn ? { body: sample.session } : { status: 401, body: { code: 'identity.refresh_invalid' } }),
    ],
    ['GET', /^\/panel\/auth\/me$/, () => ({ body: sample.owner })],
    ['GET', /^\/panel\/catalog\/categories$/, () => ({ body: sample.categories })],
    ['GET', /^\/panel\/catalog\/fabrics$/, () => ({ body: fabrics })],
    [
      'POST',
      /^\/panel\/catalog\/fabrics$/,
      (_, __, body) => {
        const added = sample.newFabric((body as Schemas['CreateFabricCommand']).name ?? '');
        fabrics = [...fabrics, added];
        return { body: added };
      },
    ],
    ['GET', /^\/panel\/catalog\/prints$/, () => ({ body: prints })],
    [
      'POST',
      /^\/panel\/catalog\/prints$/,
      (_, __, body) => {
        const added = sample.newPrint((body as Schemas['CreatePrintCommand']).name ?? '');
        prints = [...prints, added];
        return { body: added };
      },
    ],
    [
      'GET',
      /^\/panel\/catalog\/products$/,
      (_, query) => ({ body: paged(activeOnly(matching(sample.modelList, query.get('search')), query), query) }),
    ],
    ['POST', /^\/panel\/catalog\/products$/, () => ({ body: { id: sample.model.id, number: sample.model.number } })],
    [
      'GET',
      new RegExp(`^/panel/catalog/products/${uuid}$`),
      ([, id]) => (id === sample.plainModel.id ? { body: sample.plainModel } : ofModel(id, () => model)),
    ],
    [
      'POST',
      new RegExp(`^/panel/catalog/products/${uuid}/(show-in-store|hide-from-store)$`),
      ([, id, step]) => ofModel(id, () => (model = { ...model, isInStore: step === 'show-in-store' })),
    ],
    [
      'PUT',
      new RegExp(`^/panel/catalog/products/${uuid}/price$`),
      ([, id], _, body) =>
        ofModel(id, () => (model = { ...model, price: (body as Schemas['SetProductPriceRequest']).amount })),
    ],
    [
      'PUT',
      new RegExp(`^/panel/catalog/products/${uuid}/measures$`),
      ([, id], _, body) => {
        const measures = body as Schemas['MeasuresDetails'];
        return id === sample.plainModel.id
          ? { body: { ...sample.plainModel, measures } }
          : { status: 409, body: { code: 'catalog.measures_of_each_size' } };
      },
    ],
    [
      'PUT',
      new RegExp(`^/panel/catalog/products/${uuid}/sizes/${uuid}/measures$`),
      ([, id, sizeId], _, body) =>
        ofModel(id, () => {
          const measures = body as Schemas['MeasuresDetails'];
          const sizes = model.sizes.map((size) => (size.id === sizeId ? { ...size, measures } : size));
          return (model = { ...model, sizes });
        }),
    ],
    [
      'PUT',
      new RegExp(`^/panel/catalog/products/${uuid}/translations/(ar|en)$`),
      ([, id, locale], _, body) =>
        ofModel(id, () => {
          const { name, description, sizes } = body as Schemas['TranslateProductRequest'];
          const text = name ? { name, description: description || null } : null;
          const named = (size: (typeof model.sizes)[number]) => {
            const typed = sizes?.find((each) => each.id === size.id);
            return typed ? { ...size, translations: { ...size.translations, [locale!]: typed.name || null } } : size;
          };
          return (model = {
            ...model,
            translations: { ...model.translations, [locale!]: text },
            sizes: model.sizes.map(named),
          });
        }),
    ],
    [
      'GET',
      /^\/panel\/catalog\/size-translations\/(ar|en)$/,
      ([, locale]) => ({ body: locale === 'en' ? sample.sizeOffers : [] }),
    ],
    [
      'PUT',
      new RegExp(`^/panel/catalog/fabrics/${uuid}/translations/(ar|en)$`),
      ([, id, locale], _, body) => {
        const name = (body as Schemas['RenameRequest']).name || null;
        // Another fabric's name in the language is refused, as the API does.
        if (name && fabrics.some((each) => each.id !== id && each.translations[locale as 'ar' | 'en'] === name)) {
          return { status: 409, body: { code: 'catalog.name_taken' } };
        }

        fabrics = fabrics.map((each) =>
          each.id === id ? { ...each, translations: { ...each.translations, [locale!]: name } } : each,
        );
        return { body: fabrics.find((each) => each.id === id) };
      },
    ],
    ['GET', new RegExp(`^/panel/catalog/products/${uuid}/patterns$`), ([, id]) => ofModel(id, () => patterns)],
    [
      'POST',
      new RegExp(`^/panel/catalog/products/${uuid}/patterns$`),
      ([, id]) =>
        ofModel(id, () => {
          const number = Math.max(0, ...patterns.map((each) => each.number)) + 1;
          return (patterns = [...patterns, sample.newPattern(number, sample.newPhoto(photosMade++))]);
        }),
    ],
    [
      'POST',
      new RegExp(`^/panel/catalog/products/${uuid}/patterns/${uuid}/photos$`),
      ([, id, patternId]) =>
        ofModel(id, () =>
          ofPattern(patternId, (pattern) => ({
            ...pattern,
            photos: [...pattern.photos, sample.newPhoto(photosMade++)],
          })),
        ),
    ],
    [
      'PUT',
      new RegExp(`^/panel/catalog/products/${uuid}/patterns/${uuid}/photos/order$`),
      ([, id, patternId], _, body) =>
        ofModel(id, () =>
          ofPattern(patternId, (pattern) => {
            const order = (body as Schemas['ReorderPhotosRequest']).photoIds ?? [];
            return { ...pattern, photos: order.map((photoId) => pattern.photos.find((each) => each.id === photoId)!) };
          }),
        ),
    ],
    [
      'PUT',
      new RegExp(`^/panel/catalog/products/${uuid}/patterns/${uuid}/fabric$`),
      ([, id, patternId], _, body) =>
        ofModel(id, () =>
          ofPattern(patternId, (pattern) => ({
            ...pattern,
            fabricId: (body as Schemas['SetPatternFabricRequest']).fabricId ?? null,
          })),
        ),
    ],
    [
      'PUT',
      new RegExp(`^/panel/catalog/products/${uuid}/patterns/${uuid}/prints$`),
      ([, id, patternId], _, body) =>
        ofModel(id, () =>
          ofPattern(patternId, (pattern) => ({
            ...pattern,
            printIds: (body as Schemas['SetPatternPrintsRequest']).printIds ?? [],
          })),
        ),
    ],
    [
      'PUT',
      new RegExp(`^/panel/catalog/products/${uuid}/patterns/${uuid}/colours$`),
      ([, id, patternId], _, body) =>
        ofModel(id, () =>
          ofPattern(patternId, (pattern) => ({
            ...pattern,
            colours: (body as Schemas['SetPatternColoursRequest']).colours ?? [],
            coloursChosen: true,
          })),
        ),
    ],
    [
      'POST',
      new RegExp(`^/panel/catalog/products/${uuid}/patterns/${uuid}/mark-(sold-out|available)$`),
      ([, id, patternId, mark]) =>
        ofModel(id, () => ofPattern(patternId, (pattern) => ({ ...pattern, isSoldOut: mark === 'sold-out' }))),
    ],
    [
      'DELETE',
      new RegExp(`^/panel/catalog/products/${uuid}/photos/${uuid}$`),
      ([, id, photoId]) =>
        ofModel(
          id,
          () =>
            (patterns = patterns
              .map((pattern) => ({ ...pattern, photos: pattern.photos.filter((each) => each.id !== photoId) }))
              .filter((pattern) => pattern.photos.length > 0)),
        ),
    ],
    ['GET', /^\/panel\/store-page$/, () => ({ body: storePage })],
    ['GET', /^\/panel\/assistant$/, () => ({ body: { isOn: true } })],
    // The assistant finds one question and no other: «not in the how-to» is an answer too (ADR 0092).
    [
      'POST',
      /^\/panel\/assistant\/questions$/,
      (_, __, body) => ({
        body:
          (body as Schemas['AskHowToCommand']).question === sample.asked.question
            ? sample.asked.answer
            : { pieces: [], answer: null },
      }),
    ],
    [
      'PUT',
      /^\/panel\/store-page\/photos\/(top|group|cutting|sewing|checking)$/,
      ([, asked], query) => {
        const made = sample.newPhoto(pagePhotosMade++);
        return changeStorePage((photo, place, categoryId) =>
          place === asked && (categoryId ?? null) === query.get('categoryId') ? made : photo,
        );
      },
    ],
    // What the post costs a buyer (ADR 0100).
    [
      'PUT',
      /^\/panel\/store-page\/post$/,
      (_, __, body) => {
        const { price, freeFrom, revision } = body as Schemas['PostChargeDetails'];
        return { body: (storePage = { ...storePage, post: { price, freeFrom, revision: revision + 1 } }) };
      },
    ],
    // A text of every bag's page (ADR 0095): a language not sent keeps what it has, an empty one is taken off.
    [
      'PUT',
      /^\/panel\/store-page\/notes\/(care|delivery|returns)$/,
      ([, asked], _, body) => {
        const kind = asked as keyof Schemas['StoreNotesDetails'];
        const typed = body as Schemas['WriteStoreNoteRequest'];
        const there = storePage.notes[kind];
        const kept = (language: 'fa' | 'ar' | 'en') =>
          typed[language] === null ? there[language] : typed[language].trim() || null;
        const note = { fa: kept('fa'), ar: kept('ar'), en: kept('en') };
        return { body: (storePage = { ...storePage, notes: { ...storePage.notes, [kind]: note } }) };
      },
    ],
    [
      'DELETE',
      new RegExp(`^/panel/store-page/photos/${uuid}$`),
      ([, photoId]) => changeStorePage((photo) => (photo?.id === photoId ? null : photo)),
    ],
    ['GET', /^\/panel\/production\/stages$/, () => ({ body: sample.stages })],
    [
      'GET',
      new RegExp(`^/panel/production/products/${uuid}/parts$`),
      ([, id]) => (id === sample.model.id ? { body: sample.modelParts } : notFound('production.product_not_found')),
    ],
    ['GET', /^\/panel\/production\/orders$/, (_, query) => ({ body: paged(sample.orderList, query) })],
    ['GET', new RegExp(`^/panel/production/orders/${uuid}$`), ([, id]) => withOrder(id, (order) => ({ body: order }))],
    // Issuing work (task 2.9): what contractor 2 can be given, what is still with him, the rate step.
    [
      'GET',
      new RegExp(`^/panel/production/contractors/${uuid}/jobs$`),
      ([, id]) =>
        id === sample.contractorDetails.id ? { body: sample.jobs } : notFound('production.contractor_not_found'),
    ],
    [
      'GET',
      new RegExp(`^/panel/production/contractors/${uuid}/open-work-orders$`),
      ([, id]) =>
        id === sample.contractorDetails.id
          ? { body: sample.openWorkOrders }
          : notFound('production.contractor_not_found'),
    ],
    // The rate question, for contractor 2 given a job, or for another given his pieces (2.9c).
    [
      'GET',
      new RegExp(`^/panel/production/orders/${uuid}/issuing$`),
      (_, query) => ({
        body: query.get('contractorId') === sample.contractorDetails.id ? sample.issuing : sample.movingRates,
      }),
    ],
    // Receiving work (task 2.9b): who has work, and the work orders with a page.
    ['GET', /^\/panel\/production\/open-work$/, () => ({ body: sample.openWork })],
    ['GET', new RegExp(`^/panel/production/work-orders/${uuid}$`), ([, id]) => getWorkOrder(id)],
    // His account: its own page (2.10), and the credits of a work order, on its page (2.9c).
    [
      'GET',
      new RegExp(`^/panel/ledger/contractors/${uuid}$`),
      ([, id]) => (id === sample.contractorDetails.id ? { body: account } : notFound('ledger.contractor_not_found')),
    ],
    [
      'GET',
      /^\/panel\/production\/rates$/,
      (_, query) => ({
        body: sample.rateCards.find((card) => card.productId === query.get('productId')) ?? sample.rateCard,
      }),
    ],
    ['GET', /^\/panel\/production\/rates\/history$/, () => ({ body: sample.rateHistory })],
    [
      'GET',
      /^\/panel\/parties\/contractors$/,
      // Found by part of the name, as the API finds them (a contractor given work, 2.9).
      (_, query) => ({
        body: paged(
          ofStage(activeOnly(sample.contractorList, query), query).filter((each) =>
            each.fullName.includes(query.get('search') ?? ''),
          ),
          query,
        ),
      }),
    ],
    [
      'GET',
      new RegExp(`^/panel/parties/contractors/${uuid}$`),
      ([, id]) =>
        id === sample.contractorDetails.id
          ? { body: sample.contractorDetails }
          : notFound('parties.contractor_not_found'),
    ],
    [
      'GET',
      /^\/panel\/parties\/workers$/,
      (_, query) => ({ body: paged(activeOnly(sample.workerList, query), query) }),
    ],
    [
      'GET',
      new RegExp(`^/panel/parties/workers/${uuid}$`),
      ([, id]) =>
        id === sample.workerDetails.id ? { body: sample.workerDetails } : notFound('parties.worker_not_found'),
    ],
    // The materials (6.1), found by part of the name as the API finds them.
    [
      'GET',
      /^\/panel\/inventory\/materials$/,
      (_, query) => ({
        body: paged(
          activeOnly(sample.materialList, query).filter((each) => each.name.includes(query.get('search') ?? '')),
          query,
        ),
      }),
    ],
    [
      'GET',
      new RegExp(`^/panel/inventory/materials/${uuid}$`),
      ([, id]) => {
        const found = sample.materialList.find((each) => each.id === id);
        return found ? { body: found } : notFound('inventory.material_not_found');
      },
    ],
    // What there is of one, and what is running out (6.2b, ADR 0004).
    [
      'GET',
      new RegExp(`^/panel/inventory/materials/${uuid}/stock$`),
      ([, id]) => withStock(id, (stock) => ({ body: stock })),
    ],
    ['GET', /^\/panel\/inventory\/low$/, () => ({ body: sample.lowMaterials })],
    // The workshop's own accounts (7.1b, ADR 0093), and the rows of one, the last first.
    ['GET', /^\/panel\/money-accounts$/, () => ({ body: money.map(sample.moneyDetails) })],
    [
      'GET',
      new RegExp(`^/panel/money-accounts/${uuid}$`),
      ([, id]) => ofMoney(id, (account) => ({ body: sample.moneyDetails(account) })),
    ],
    [
      'GET',
      new RegExp(`^/panel/money-accounts/${uuid}/movements$`),
      ([, id], query) => ofMoney(id, (account) => ({ body: paged(account.rows.toReversed(), query) })),
    ],
    ['GET', /^\/panel\/expense-categories$/, () => ({ body: expenseCategories })],
    [
      'GET',
      /^\/panel\/reports\/spending$/,
      (_, query) => ({ body: sample.spending(money, query.get('from')!, query.get('to')!) }),
    ],
    ['GET', /^\/panel\/users$/, () => ({ body: sample.users })],
    // The owner's SMS page (10.1d, ADR 0055).
    ['GET', /^\/panel\/sms\/groups$/, () => ({ body: smsGroups })],
    ['GET', /^\/panel\/sms\/messages$/, (_, query) => ({ body: paged(sentSmsFound(query), query) })],
    // The contractors' reports (2.11b), read only.
    ['GET', /^\/panel\/reports\/contractors\/balances$/, () => ({ body: sample.balances })],
    ['GET', /^\/panel\/reports\/contractors\/work-out$/, () => ({ body: sample.workOut })],
    ['GET', /^\/panel\/reports\/contractors\/quality$/, () => ({ body: sample.quality })],
    // The writes the behaviour tests make (overlays.spec.ts, keyboard.spec.ts). Each answers what
    // the API would, without keeping anything: a later read answers the sample data again.
    ['POST', /^\/panel\/parties\/contractors$/, () => ({ body: sample.contractorDetails })],
    [
      'PUT',
      new RegExp(`^/panel/parties/contractors/${uuid}/iban$`),
      ([, id]) =>
        id === sample.contractorDetails.id
          ? { body: sample.contractorDetails }
          : notFound('parties.contractor_not_found'),
    ],
    // A material as it was sent; one whose name the list has already is refused, as the API refuses it.
    [
      'POST',
      /^\/panel\/inventory\/materials$/,
      (_, __, body) => {
        const fields = body as Schemas['CreateMaterialCommand'];
        return sample.materialList.some((each) => each.name === fields.name)
          ? { status: 409, body: { code: 'inventory.name_taken' } }
          : { body: { ...sample.materialList[0]!, ...fields } };
      },
    ],
    [
      'PUT',
      new RegExp(`^/panel/inventory/materials/${uuid}$`),
      ([, id], __, body) => {
        const found = sample.materialList.find((each) => each.id === id);
        return found ? { body: { ...found, ...(body as object) } } : notFound('inventory.material_not_found');
      },
    ],
    // A purchase, a count and a row taken back, each answered with the whole stock after it.
    [
      'POST',
      new RegExp(`^/panel/inventory/materials/${uuid}/purchases$`),
      ([, id], __, body) =>
        withStock(id, (stock) => {
          const { amount, receivedOn, onShelfAtCount } = body as Schemas['PurchaseRequest'];
          return {
            body: sample.withMovement(stock, {
              kind: 'purchase',
              amount: amount!,
              receivedOn: receivedOn!,
              onShelfAtCount,
            }),
          };
        }),
    ],
    [
      'POST',
      new RegExp(`^/panel/inventory/materials/${uuid}/counts$`),
      ([, id], __, body) =>
        withStock(id, (stock) => ({
          body: sample.withMovement(stock, { kind: 'count', amount: (body as Schemas['CountRequest']).amount! }),
        })),
    ],
    [
      'POST',
      new RegExp(`^/panel/inventory/materials/${uuid}/movements/${uuid}/reversal$`),
      ([, id, movementId], __, body) =>
        withStock(id, (stock) => ({
          body: sample.withTakenBack(stock, movementId!, (body as Schemas['MovementReversalRequest']).reason!),
        })),
    ],
    // A new account, its name, kind and switch, and its rows (7.1b, ADR 0093).
    [
      'POST',
      /^\/panel\/money-accounts$/,
      (_, __, body) => {
        const { name, kind, openingBalance } = body as Schemas['CreateMoneyAccountCommand'];
        if (money.some((each) => each.name === name)) {
          return { status: 409, body: { code: 'money_account.name_taken' } };
        }

        const added = sample.newMoneyAccount(name!, kind!);
        money = [...money, added];
        return openingBalance
          ? changeMoney(added.id, () =>
              sample.withMoneyRow(money, added.id, {
                kind: 'opening',
                amount: openingBalance,
                occurredOn: added.openedOn,
              }),
            )
          : { body: sample.moneyDetails(added) };
      },
    ],
    [
      'PUT',
      new RegExp(`^/panel/money-accounts/${uuid}$`),
      ([, id], __, body) =>
        changeMoney(id, () => money.map((each) => (each.id === id ? { ...each, ...(body as object) } : each))),
    ],
    [
      'POST',
      new RegExp(`^/panel/money-accounts/${uuid}/(deactivate|activate)$`),
      ([, id, turn]) =>
        changeMoney(id, () =>
          money.map((each) => (each.id === id ? { ...each, isActive: turn === 'activate' } : each)),
        ),
    ],
    [
      'POST',
      new RegExp(`^/panel/money-accounts/${uuid}/movements$`),
      ([, id], __, body) => {
        const { kind, amount, occurredOn, reason, expenseCategoryId } = body as Schemas['MoneyMovementRequest'];
        const category = expenseCategories.find((each) => each.id === expenseCategoryId);
        if (kind === 'out' && !category) {
          return notFound('expense_category.not_found');
        }

        return writeMoney(id, body, () =>
          sample.withMoneyRow(money, id!, {
            kind: kind!,
            amount: kind === 'in' ? amount! : -amount!,
            occurredOn: occurredOn!,
            reason,
            expenseCategory: category ? { id: category.id, name: category.name } : null,
          }),
        );
      },
    ],
    [
      'POST',
      new RegExp(`^/panel/money-accounts/${uuid}/transfers$`),
      ([, id], __, body) => {
        const { toAccountId, amount, occurredOn } = body as Schemas['MoneyTransferRequest'];
        return writeMoney(id, body, () =>
          sample.withMoneyRow(money, id!, {
            kind: 'transfer',
            amount: -amount!,
            occurredOn: occurredOn!,
            toAccountId: toAccountId!,
          }),
        );
      },
    ],
    [
      'POST',
      new RegExp(`^/panel/money-accounts/${uuid}/opening$`),
      ([, id], __, body) =>
        writeMoney(id, body, () =>
          sample.withMoneyRow(money, id!, {
            kind: 'opening',
            amount: (body as Schemas['OpeningBalanceRequest']).amount!,
            occurredOn: money.find((each) => each.id === id)!.openedOn,
          }),
        ),
    ],
    [
      'POST',
      new RegExp(`^/panel/money-accounts/${uuid}/movements/${uuid}/reversal$`),
      ([, id, movementId], __, body) =>
        writeMoney(id, body, () =>
          sample.withMoneyTakenBack(money, id!, movementId!, (body as Schemas['MoneyMovementReversalRequest']).reason!),
        ),
    ],
    // What its money goes on: one added, renamed, switched on or off (7.3, ADR 0096).
    [
      'POST',
      /^\/panel\/expense-categories$/,
      (_, __, body) => {
        const name = (body as Schemas['CreateExpenseCategoryCommand']).name!;
        if (isNameTaken(name)) {
          return nameTaken;
        }

        const added = sample.newExpenseCategory(name);
        expenseCategories = [...expenseCategories, added];
        return { body: added };
      },
    ],
    [
      'PUT',
      new RegExp(`^/panel/expense-categories/${uuid}$`),
      ([, id], __, body) => {
        const { name } = body as { name: string };
        return isNameTaken(name, id) ? nameTaken : changeExpenseCategory(id, { name });
      },
    ],
    [
      'PUT',
      new RegExp(`^/panel/expense-categories/${uuid}/reminder$`),
      ([, id], __, body) => {
        const { day } = body as Schemas['ExpenseReminderRequest'];
        // Another day does not begin the reminder again.
        const since = expenseCategories.find((each) => each.id === id)?.remindedSince ?? sample.today;
        return day !== null && (day < 1 || day > 31)
          ? { status: 400, body: { code: 'expense_category.reminder_day_out_of_range' } }
          : changeExpenseCategory(id, { reminderDay: day, remindedSince: day === null ? null : since });
      },
    ],
    [
      'POST',
      new RegExp(`^/panel/expense-categories/${uuid}/(deactivate|activate)$`),
      ([, id, turn]) => {
        const found = expenseCategories.find((each) => each.id === id);
        const isActive = turn === 'activate';
        // Switched on again, its reminder begins again.
        const begins = isActive && found?.isActive === false && found.reminderDay !== null;
        return changeExpenseCategory(id, { isActive, ...(begins && { remindedSince: sample.today }) });
      },
    ],
    ['POST', /^\/panel\/production\/rates$/, () => ({ body: sample.rateHistory[0] })],
    // A new order is not started: no work order is issued from it yet.
    ['POST', /^\/panel\/production\/orders$/, () => ({ body: sample.unstartedOrder })],
    ['POST', /^\/panel\/production\/work-orders$/, () => ({ body: sample.issuedWorkOrder })],
    [
      'POST',
      new RegExp(`^/panel/production/work-orders/${uuid}/deliveries$`),
      ([, id], __, body) => {
        const { accepted, rework, rejected } = body as DeliveryCounts;
        return changeWorkOrder(id, (workOrder) => sample.delivered(workOrder, { accepted, rework, rejected }));
      },
    ],
    [
      'POST',
      new RegExp(`^/panel/production/work-orders/${uuid}/deliveries/${uuid}/correction$`),
      ([, id, delivery], __, body) => {
        const { reason, accepted, rework, rejected } = body as DeliveryCounts & { reason: string };
        return changeWorkOrder(id, (workOrder) =>
          sample.corrected(workOrder, delivery ?? '', reason, { accepted, rework, rejected }),
        );
      },
    ],
    [
      'POST',
      new RegExp(`^/panel/production/work-orders/${uuid}/moves$`),
      ([, id], __, body) => {
        const { quantity } = body as Schemas['MoveRequest'];
        return changeWorkOrder(id, (workOrder) => sample.moved(workOrder, quantity ?? 0));
      },
    ],
    [
      'POST',
      new RegExp(`^/panel/production/work-orders/${uuid}/cancellation$`),
      ([, id], __, body) => {
        const { reason } = body as Schemas['CancellationRequest'];
        return changeWorkOrder(id, (workOrder) => sample.cancelled(workOrder, reason ?? ''));
      },
    ],
    [
      'POST',
      new RegExp(`^/panel/ledger/contractors/${uuid}/credits$`),
      (_, __, body) => {
        const { workOrderId, amount, reason } = body as Schemas['CreditRequest'];
        account = sample.withCredit(account, {
          workOrderId: workOrderId ?? '',
          amount: amount ?? 0,
          reason: reason ?? '',
        });
        return { body: account };
      },
    ],
    // What is typed on the account's own page (2.10), and which of the workshop's accounts it can leave (7.1c).
    ['GET', /^\/panel\/ledger\/payment-accounts$/, () => ({ body: sample.paymentAccounts(money) })],
    [
      'POST',
      new RegExp(`^/panel/ledger/contractors/${uuid}/transfers$`),
      (_, __, body) => {
        const { kind, amount, fromAccountId, paidOn, bankReference } = body as Schemas['TransferRequest'];
        const from = sample.paymentAccounts(money).accounts.find((each) => each.id === fromAccountId);
        if (!from) {
          return notFound('ledger.payment_account_not_found');
        }

        account = sample.withEntry(account, kind ?? 'payment', -(amount ?? 0), {
          transfer: {
            paidOn: paidOn ?? sample.today,
            maskedIban: account.contractor.maskedIban ?? '',
            bankReference: bankReference ?? null,
            fromAccount: from,
          },
        });
        return { body: account };
      },
    ],
    [
      'POST',
      new RegExp(`^/panel/ledger/contractors/${uuid}/deductions$`),
      (_, __, body) => {
        const { amount, reason } = body as Schemas['DeductionRequest'];
        account = sample.withEntry(account, 'deduction', -(amount ?? 0), { reason: reason ?? null });
        return { body: account };
      },
    ],
    [
      'POST',
      new RegExp(`^/panel/ledger/contractors/${uuid}/entries/${uuid}/reversal$`),
      ([, , entryId], __, body) => {
        const { reason } = body as Schemas['ReversalRequest'];
        const entry = account.entries.find((each) => each.id === entryId);
        if (!entry) {
          return notFound('ledger.entry_not_found');
        }

        account = sample.withEntry(account, entry.kind, -entry.amount, { reason: reason ?? null, reverses: entry.id });
        return { body: account };
      },
    ],
    [
      'PUT',
      new RegExp(`^/panel/production/orders/${uuid}$`),
      // On the revision after the one sent, as the API raises it.
      ([, id], __, body) =>
        withOrder(id, (order) => ({
          body: {
            ...order,
            revision: ((body as Schemas['ChangeProductionOrderRequest']).revision ?? order.revision) + 1,
          },
        })),
    ],
    [
      'PUT',
      new RegExp(`^/panel/production/orders/${uuid}/counts$`),
      // The counts as sent, on the revision after the one sent, as the API raises it (ADR 0042).
      ([, id], __, body) => {
        const { revision, cut, ready } = body as Schemas['ProductionOrderCountsRequest'];
        return withOrder(id, (order) => ({
          body: { ...order, revision: (revision ?? order.revision) + 1, progress: { ...order.progress, cut, ready } },
        }));
      },
    ],
    [
      'POST',
      new RegExp(`^/panel/production/orders/${uuid}/(close|reopen)$`),
      ([, id, step]) =>
        withOrder(id, (order) => ({
          body:
            step === 'close'
              ? { ...order, status: 'closed', closedAt: sample.now.toISOString(), revision: order.revision + 1 }
              : { ...order, revision: order.revision + 1 },
        })),
    ],
    [
      'DELETE',
      new RegExp(`^/panel/parties/contractors/${uuid}/iban$`),
      ([, id]) =>
        id === sample.contractorDetails.id
          ? { body: { ...sample.contractorDetails, maskedIban: null } }
          : notFound('parties.contractor_not_found'),
    ],
    ['POST', /^\/panel\/users$/, () => ({ body: sample.newUser })],
    [
      'POST',
      new RegExp(`^/panel/users/${uuid}/numbers/${uuid}/deactivate$`),
      ([, userId, numberId]) => {
        const user = sample.users.find((each) => each.id === userId);
        return user
          ? {
              body: {
                ...user,
                loginNumbers: user.loginNumbers.map((each) =>
                  each.id === numberId ? { ...each, isActive: false } : each,
                ),
              },
            }
          : notFound('identity.user_not_found');
      },
    ],
    [
      'POST',
      /^\/panel\/sms\/groups\/([a-z_]+)\/(on|off)$/,
      ([, key, to]) => {
        const group = smsGroups.find((each) => each.group === key);
        if (!group) {
          return notFound('sms.group_not_found');
        }

        // A turn to where it already is changes nothing and writes nothing (ADR 0055 point 4).
        const isOn = to === 'on';
        if (group.isOn !== isOn) {
          const turned = { ...group, isOn, lastChange: { at: sample.now.toISOString(), by: sample.owner.fullName } };
          smsGroups = smsGroups.map((each) => (each.group === key ? turned : each));
        }

        return { body: smsGroups.find((each) => each.group === key) };
      },
    ],
    ['POST', /^\/panel\/auth\/logout$/, () => ({ status: 204 })],
    [
      'GET',
      new RegExp(`^/panel/history/contractors/${uuid}$`),
      ([, id]) =>
        id === sample.contractorDetails.id
          ? { body: sample.contractorHistory }
          : notFound('parties.contractor_not_found'),
    ],
  ];
}

/**
 * Answers every request to the API from the sample data, in the browser, so a screenshot needs
 * no database, SMS or backend and every run sees the same page (ADR 0028). A request with no
 * answer here is answered 500 and recorded, and the test fails naming it: a page that starts
 * calling something new must get its sample answer, never a silent error state in the picture.
 */
export async function answerApi(page: Page, { signedIn }: { signedIn: boolean }): Promise<string[]> {
  const unanswered: string[] = [];
  const table = routes(signedIn);

  await page.route('**/panel/**', async (route) => {
    const request = route.request();
    const url = new URL(request.url());
    for (const [method, path, handler] of table) {
      const match = method === request.method() ? path.exec(url.pathname) : null;
      if (match) {
        // A photo is sent as the file itself, every other body is JSON.
        const isFile = request.headers()['content-type'] === 'application/octet-stream';
        const body: unknown = !isFile && request.postData() ? request.postDataJSON() : null;
        const answer = handler(match, url.searchParams, body);
        await route.fulfill({ status: answer.status ?? 200, json: answer.body });
        return;
      }
    }

    unanswered.push(`${request.method()} ${url.pathname}${url.search}`);
    await route.fulfill({ status: 500, json: { code: 'screens.unanswered' } });
  });

  // The photos' files, beside the panel's door (ADR 0067).
  await page.route('**/photos/*/*.{avif,jpg}', async (route) => {
    const { pathname } = new URL(route.request().url());
    const drawing = sample.photoDrawing(pathname.split('/')[2]!);
    if (drawing) {
      await route.fulfill({ contentType: 'image/svg+xml', body: drawing });
      return;
    }

    unanswered.push(`GET ${pathname}`);
    await route.fulfill({ status: 404 });
  });

  return unanswered;
}
