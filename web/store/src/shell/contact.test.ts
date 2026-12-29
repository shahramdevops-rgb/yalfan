import { describe, expect, it } from 'vitest';
import {
  instagramHref,
  landlineHref,
  landlineIn,
  offersTelegram,
  phoneHref,
  phoneIn,
  phoneNumber,
  telegramHref,
} from './contact';

describe('the workshop’s number', () => {
  it('is dialled whole, with the country’s code, wherever the phone is', () => {
    expect(phoneNumber).toBe('+989124250954');
    expect(phoneHref).toBe('tel:+989124250954');
  });

  it('is read in Persian the way it is dialled in Iran, in Persian digits', () => {
    expect(phoneIn('fa')).toBe('۰۹۱۲ ۴۲۵ ۰۹۵۴');
  });

  it('is read from abroad with the country’s code, in each language’s digits', () => {
    expect(phoneIn('ar')).toBe('+٩٨ ٩١٢ ٤٢٥ ٠٩٥٤');
    expect(phoneIn('en')).toBe('+98 912 425 0954');
  });
});

describe('the workshop’s landline', () => {
  it('is dialled whole, and read in the groups of a city’s number', () => {
    expect(landlineHref).toBe('tel:+988134422401');
    expect(landlineIn('fa')).toBe('۰۸۱ ۳۴۴۲ ۲۴۰۱');
    expect(landlineIn('ar')).toBe('+٩٨ ٨١ ٣٤٤٢ ٢٤٠١');
    expect(landlineIn('en')).toBe('+98 81 3442 2401');
  });
});

describe('the workshop’s Telegram', () => {
  it('opens a chat with the same number', () => {
    expect(telegramHref).toBe('https://t.me/+989124250954');
  });

  it('is offered to the visitors from abroad', () => {
    expect(offersTelegram('ar')).toBe(true);
    expect(offersTelegram('en')).toBe(true);
    expect(offersTelegram('fa')).toBe(false);
  });
});

describe('the workshop’s Instagram', () => {
  it('opens its page', () => {
    expect(instagramHref).toBe('https://www.instagram.com/yalfan_bag/');
  });
});
