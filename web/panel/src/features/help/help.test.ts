import { describe, expect, it } from 'vitest';
import { helpGroups, helpTopics, type HelpSlug } from '../../shared/i18n/help.fa';
import source from '../../shared/i18n/help.fa.ts?raw';
import { findTopic, findTopics, quotedParts } from './help';

const textsOf = (topic: (typeof helpTopics)[number]) =>
  [topic.title, topic.intro, topic.mistake, ...topic.steps, ...(topic.notes ?? [])].filter(
    (text): text is string => text !== undefined,
  );

describe('the how-to', () => {
  it('gives each piece an address of its own, in a part of the page that holds some', () => {
    const slugs = helpTopics.map((topic) => topic.slug);
    expect(new Set(slugs).size).toBe(slugs.length);
    expect(helpGroups.filter((group) => !helpTopics.some((topic) => topic.group === group))).toEqual([]);
    expect(helpTopics.filter((topic) => topic.see?.includes(topic.slug))).toEqual([]);
    expect(findTopic('give-work')?.slug).toBe('give-work');
    expect(findTopic('nothing')).toBeUndefined();
  });

  it('leaves no gap of a message unfilled', () => {
    expect(helpTopics.flatMap(textsOf).filter((text) => /[{}]/.test(text))).toEqual([]);
  });

  // A name written by hand would stay as it was when the button is given another one.
  it('reads every quoted name from the words of the screens', () => {
    const byHand = source
      .split('\n')
      .filter((line) => line.includes('«') && !/^\s*(\/\/|\/?\*)/.test(line) && !line.includes('return `«${text}»`'));
    expect(byHand).toEqual([]);
    expect(helpTopics.flatMap(textsOf).filter((text) => text.includes('«')).length).toBeGreaterThan(40);
  });

  it('cuts a button that goes on with a number or a name', () => {
    expect(findTopic('give-work')?.steps.at(-1)).toContain('«صدور برگهٔ کار» را بزنید');
    expect(findTopic('settle')?.steps[2]).toContain('«تسویهٔ … برگهٔ کار» را بزنید');
    expect(findTopic('credit')?.steps[1]).toContain('«دفتر کامل» را بزنید');
  });
});

describe('a question', () => {
  // As people type, not as the pieces are written: without the joiner, with the endings of speech.
  const asked: [string, HelpSlug][] = [
    ['کیف رو چجوری اضافه کنم؟', 'new-model'],
    ['مدل جدید', 'new-model'],
    ['نرخ دوخت رو از کجا عوض کنم', 'new-model'],
    ['کنتراتی جدید ثبت کنم', 'new-contractor'],
    ['پیمانکار تازه اومده', 'new-contractor'],
    ['چجوری سفارش جدید ثبت کنم', 'new-order'],
    ['سفارشو ببندم', 'close-order'],
    ['تعداد بریده رو کجا بنویسم', 'cut-and-ready'],
    ['اماده', 'cut-and-ready'],
    ['چطوری کار بدم به پیمانکار', 'give-work'],
    ['پرینت برگه کار', 'print-slip'],
    ['کار اورده تحویل بگیرم', 'receive-work'],
    ['تحویل رو غلط زدم', 'correct-delivery'],
    ['انتقال کار به نفر دیگه', 'move-work'],
    ['برگه کار رو باطل کنم', 'cancel-work-order'],
    ['مساعده', 'pay'],
    ['پیش پرداخت بدم', 'pay'],
    ['پول واریز کردم کجا ثبت کنم', 'pay'],
    ['پول پیمانکارو چجوری بدم', 'pay'],
    ['از پیمانکار کم کنم', 'deduct'],
    ['جریمه', 'deduct'],
    ['تسویه حساب', 'settle'],
    ['رسید تسویه', 'settle'],
    ['پرداخت رو اشتباه ثبت کردم', 'take-back-entry'],
    ['مزدش رو کم دادیم', 'credit'],
    ['حساب بانکی کارگاه رو کجا اضافه کنم', 'new-money-account'],
    ['صندوق جدید', 'new-money-account'],
    ['موجودی بانک', 'new-money-account'],
    ['پول اجاره رو دادم', 'record-money'],
    ['قبض برق', 'record-money'],
    ['حقوق کارگرا رو دادم', 'record-money'],
    ['این ماه چقدر خرج کردیم', 'month-spending'],
    ['جمع هزینه های ماه قبل', 'month-spending'],
    ['خرج ماهانه کارگاه', 'month-spending'],
    ['اجاره یادم نره', 'monthly-expenses'],
    ['یادآوری قبض هر ماه', 'monthly-expenses'],
    ['دسته خرج جدید اضافه کنم', 'expense-categories'],
    ['نوع هزینه ها رو عوض کنم', 'expense-categories'],
    ['از بانک پول برداشتم گذاشتم صندوق', 'record-money'],
    ['پول فروش اومد کجا بنویسم', 'record-money'],
    ['موجودی بانک رو اشتباه زدم', 'correct-money'],
    ['موجودی با بانک نمیخونه', 'correct-money'],
    ['پارچه خریدیم کجا ثبت کنم', 'buy-material'],
    ['زیپ چقدر مونده', 'count-material'],
    ['انبار رو چجوری بشمارم', 'count-material'],
    ['خرید پارچه رو اشتباه زدم', 'correct-stock'],
    ['شمارش انبار غلط شد', 'correct-stock'],
    ['متن ارسال فروشگاه رو عوض کنم', 'store-notes'],
    ['شستشوی کیف رو کجا بنویسم', 'store-notes'],
    ['مرجوعی کالا', 'store-notes'],
    ['کیف توی سایت تموم شده', 'sold-out'],
    ['این کیف رو دیگه نداریم ناموجود کنم', 'sold-out'],
  ];

  it.each(asked)('«%s» finds its piece first', (question, slug) => {
    expect(findTopics(question)?.[0]?.slug).toBe(slug);
  });

  it('is no search while it says no job, and says so when no piece holds it', () => {
    expect(findTopics('')).toBeNull();
    expect(findTopics('  چطور؟ ')).toBeNull();
    expect(findTopics('هواپیما')).toEqual([]);
  });

  it('finds a word still being typed', () => {
    expect(findTopics('تسو')?.[0]?.slug).toBe('settle');
  });
});

it('sets the quoted words of a sentence apart', () => {
  expect(quotedParts('در منو «صدور کار» را بزنید.')).toEqual([
    { part: 'در منو ', quoted: false },
    { part: '«صدور کار»', quoted: true },
    { part: ' را بزنید.', quoted: false },
  ]);
});
