import { describe, expect, it } from 'vitest';
import { errorMessage } from '../../shared/i18n/fa';
import type { ProductDetails } from './productsApi';
import { isPartly, offeredFor, refusedTexts, sameTexts, savedTexts } from './translations';

const size = (id: string, name: string, en: string | null) => ({ id, name, translations: { ar: null, en } });

const model = (change: object = {}) =>
  ({
    name: 'کوله شهری',
    description: 'کوله سبک',
    translations: { ar: null, en: { name: 'City Backpack', description: 'Light.' } },
    sizes: [size('s1', 'کوچک', 'Small'), size('s2', 'بزرگ', null)],
    ...change,
  }) as unknown as ProductDetails;

describe('the texts of a language', () => {
  it('starts the form from what is saved, empty where nothing is', () => {
    expect(savedTexts(model(), 'en')).toEqual({
      name: 'City Backpack',
      description: 'Light.',
      sizes: { s1: 'Small', s2: '' },
    });
    expect(savedTexts(model(), 'ar')).toEqual({ name: '', description: '', sizes: { s1: '', s2: '' } });
  });

  it('sees no change in spaces at the ends, and one in any text', () => {
    const saved = savedTexts(model(), 'en');
    expect(sameTexts({ ...saved, name: ' City Backpack ' }, saved)).toBe(true);
    expect(sameTexts({ ...saved, description: '' }, saved)).toBe(false);
    expect(sameTexts({ ...saved, sizes: { s1: 'Small', s2: 'Large' } }, saved)).toBe(false);
  });

  it("offers another model's word for a size that has none, never over its own", () => {
    const offers = [
      { name: 'بزرگ', translation: 'Large' },
      { name: 'کوچک', translation: 'Mini' },
    ];
    const [small, large] = model().sizes as [ProductDetails['sizes'][0], ProductDetails['sizes'][0]];
    expect(offeredFor(large, 'en', offers)).toBe('Large');
    expect(offeredFor(small, 'en', offers)).toBeUndefined();
    expect(offeredFor(large, 'en', undefined)).toBeUndefined();
  });

  it('says a page is still partly Persian: its description or a size', () => {
    const named = [size('s1', 'کوچک', 'Small')];
    expect(isPartly(model(), 'en')).toBe(true);
    expect(isPartly(model({ sizes: named }), 'en')).toBe(false);
    expect(
      isPartly(model({ sizes: named, translations: { ar: null, en: { name: 'Bag', description: null } } }), 'en'),
    ).toBe(true);
    // No description in Persian is none to translate.
    expect(
      isPartly(
        model({ sizes: [], description: null, translations: { ar: null, en: { name: 'Bag', description: null } } }),
        'en',
      ),
    ).toBe(false);
  });

  it('puts a refusal at the box it names, a size by its place in what was sent', () => {
    const refused = refusedTexts(
      {
        code: 'errors.validation',
        errors: [
          { field: 'description', code: 'catalog.text_not_english' },
          { field: 'sizes[1].name', code: 'catalog.name_too_long' },
        ],
      },
      ['s1', 's2'],
    );
    expect(refused).toEqual({
      description: errorMessage('catalog.text_not_english'),
      s2: errorMessage('catalog.name_too_long'),
    });
    expect(refusedTexts({ code: 'catalog.name_taken' }, [])).toEqual({ name: errorMessage('catalog.name_taken') });
    expect(refusedTexts({ code: 'catalog.size_name_duplicate' }, ['s1'])).toEqual({});
  });
});
