import { describe, expect, it } from 'vitest';
import {
  deliveryText,
  emptyText,
  failureText,
  groupName,
  groupOffNotice,
  kindName,
  kindsOf,
  lastTurnText,
  reasonOf,
  stateName,
  states,
} from './sms';
import type { SentSms, SentSmsState, SmsGroup } from './smsApi';

// 10:15 in Tehran on 20 Azar 1405.
const turnedAt = '2026-12-11T06:45:00Z';

const group = (isOn: boolean, lastChange: SmsGroup['lastChange'] = null): SmsGroup => ({
  group: 'contractor_money',
  isOn,
  kinds: ['payment', 'advance', 'deduction', 'credit', 'entry_reversed'],
  lastChange,
});

const sms = (state: SentSmsState, changes: Partial<SentSms> = {}): SentSms => ({
  id: 'm1',
  queuedAt: '2026-12-11T06:42:00Z',
  mobileNumber: '09123456789',
  recipient: 'علی رضایی',
  kind: 'payment',
  group: 'contractor_money',
  text: 'یلفان: ۱۸٬۰۰۰٬۰۰۰ ریال به شبای شما واریز شد.\nلغو11',
  state,
  attempts: 1,
  nextAttemptAt: null,
  sentAt: null,
  failure: null,
  deliveryCode: null,
  ...changes,
});

describe('the groups', () => {
  it("names each group in the panel's words, and one it does not know as another group", () => {
    expect(groupName('contractor_work')).toBe('کار کنتراتی');
    expect(groupName('contractor_money')).toBe('پول کنتراتی');
    expect(groupName('late')).toBe('دیرکرد');
    expect(groupName('worker_pay')).toBe('گروه دیگر');
  });

  it("names each kind in the messages' words, never a raw key", () => {
    expect(kindName('delivery_checked')).toBe('تحویل و بررسی');
    expect(kindName('credit')).toBe('کم‌پرداخت');
    expect(kindName('late_summary')).toBe('خلاصهٔ روزانه برای مدیر کارگاه');
    expect(kindName('payslip')).toBe('پیامک دیگر');
  });

  it('lists the messages a group holds under its name', () => {
    expect(kindsOf(group(true))).toBe('واریز، مساعده، کسر، کم‌پرداخت، پس گرفتن اشتباه');
  });

  it('says since when a group is as it is, and who turned it', () => {
    expect(lastTurnText(group(false, { at: turnedAt, by: 'شهرام' }))).toBe(
      'خاموش از ۲۰ آذر ۱۴۰۵، ساعت ۱۰:۱۵، به دست شهرام',
    );
    expect(lastTurnText(group(true, { at: turnedAt, by: 'شهرام' }))).toBe(
      'روشن از ۲۰ آذر ۱۴۰۵، ساعت ۱۰:۱۵، به دست شهرام',
    );
    expect(lastTurnText(group(true, { at: turnedAt, by: null }))).toBe('روشن از ۲۰ آذر ۱۴۰۵، ساعت ۱۰:۱۵، به دست سیستم');
  });

  it('says nothing for a group nobody has turned yet', () => {
    expect(lastTurnText(group(true))).toBeNull();
  });
});

describe('the notice over a group that is off', () => {
  it('says since when nothing of it was sent', () => {
    expect(groupOffNotice(group(false, { at: turnedAt, by: 'شهرام' }))).toBe(
      'گروه «پول کنتراتی» از ۲۰ آذر ۱۴۰۵، ساعت ۱۰:۱۵ خاموش است؛ از آن زمان پیامکی از آن فرستاده نشده.',
    );
    expect(groupOffNotice(group(false))).toBe('گروه «پول کنتراتی» خاموش است؛ پیامکی از آن فرستاده نمی‌شود.');
  });

  it('says nothing for a group that is on, or for all of them', () => {
    expect(groupOffNotice(group(true, { at: turnedAt, by: 'شهرام' }))).toBeNull();
    expect(groupOffNotice(undefined)).toBeNull();
  });
});

describe('the states', () => {
  it('has a word and a colour for each, the trouble in the danger colour', () => {
    expect(stateName('delivered')).toBe('رسید');
    expect(stateName('failed')).toBe('فرستاده نشد');
    expect(states.failed).toBe('danger');
    expect(states.notDelivered).toBe('danger');
    expect(states.retrying).toBe('warning');
    expect(states.delivered).toBe('brand');
  });
});

describe('why the provider did not take a message', () => {
  it("says the reasons the owner can act on in the workshop's words", () => {
    expect(failureText('411')).toBe('شمارهٔ موبایل درست نیست.');
    expect(failureText('418')).toBe('اعتبار پنل پیامک تمام شده است؛ باید پنل را شارژ کرد.');
  });

  it('says a provider that did not answer, however it did not', () => {
    for (const failure of ['network', 'timeout', '409', 'http_502']) {
      expect(failureText(failure)).toBe('سرویس پیامک جواب نداد.');
    }
  });

  it('sends the settings and the text to the developer', () => {
    for (const failure of ['401', '403', '412', '501', 'closed']) {
      expect(failureText(failure)).toBe('پنل پیامک درست وصل نیست؛ به برنامه‌نویس خبر بدهید.');
    }

    for (const failure of ['413', '422', 'error']) {
      expect(failureText(failure)).toBe('متن این پیامک فرستادنی نبود؛ به برنامه‌نویس خبر بدهید.');
    }
  });

  it('names a code it does not know in Persian digits', () => {
    expect(failureText('424')).toBe('سرویس پیامک آن را نپذیرفت (کد ۴۲۴).');
  });
});

describe('why a message did not reach the phone', () => {
  it('reads the delivery status', () => {
    expect(deliveryText('14')).toBe('صاحب این شماره پیامک‌های یلفان را بسته است.');
    expect(deliveryText('6')).toBe('اپراتور به گوشی نرساند؛ شاید خاموش یا بیرون از دسترس بود.');
    expect(deliveryText('11')).toBe('اپراتور به گوشی نرساند؛ شاید خاموش یا بیرون از دسترس بود.');
    expect(deliveryText('13')).toBe('سرویس پیامک فرستادنش را لغو کرد.');
    expect(deliveryText(null)).toBe('به گوشی نرسید.');
  });
});

describe('the line under a message', () => {
  it('says nothing under one delivered', () => {
    expect(reasonOf(sms('delivered', { deliveryCode: '10' }))).toBeNull();
  });

  it('says one queued goes in a moment, and one on its way has no word yet', () => {
    expect(reasonOf(sms('queued', { attempts: 0 }))).toEqual({
      text: 'تا چند ثانیهٔ دیگر فرستاده می‌شود.',
      tone: 'muted',
    });
    expect(reasonOf(sms('onItsWay'))?.text).toBe('سرویس پیامک آن را گرفت؛ هنوز خبر رسیدنش نیامده.');
  });

  it('says why one is tried again, and when', () => {
    // 10:20 in Tehran.
    expect(reasonOf(sms('retrying', { failure: 'timeout', nextAttemptAt: '2026-12-11T06:50:00Z' }))).toEqual({
      text: 'سرویس پیامک جواب نداد. ساعت ۱۰:۲۰ دوباره فرستاده می‌شود.',
      tone: 'warning',
    });
  });

  it('says a refusal of the message itself as it is, since it was given up at once', () => {
    expect(reasonOf(sms('failed', { failure: '411' }))).toEqual({ text: 'شمارهٔ موبایل درست نیست.', tone: 'danger' });
  });

  it('says a day of tries went by for any other failure, with the last reason', () => {
    expect(reasonOf(sms('failed', { failure: '418', attempts: 27 }))?.text).toBe(
      'یک روز تلاش شد و فرستاده نشد. آخرین علت: اعتبار پنل پیامک تمام شده است؛ باید پنل را شارژ کرد.',
    );
    expect(reasonOf(sms('failed', { failure: 'expired', attempts: 0 }))?.text).toBe(
      'یک روز در نوبت ماند و فرستاده نشد.',
    );
  });

  it('says why one did not arrive, and that the provider no longer knows', () => {
    expect(reasonOf(sms('notDelivered', { deliveryCode: '14' }))).toEqual({
      text: 'صاحب این شماره پیامک‌های یلفان را بسته است.',
      tone: 'danger',
    });
    expect(reasonOf(sms('unknown', { deliveryCode: '100' }))?.text).toBe('سرویس پیامک تا دو روز خبری از رسیدنش نداد.');
  });
});

describe('the list with no messages', () => {
  it('says what was asked for', () => {
    expect(emptyText('حسن', 'late')).toBe('برای «حسن» پیامکی پیدا نشد.');
    expect(emptyText('', 'late')).toBe('از این گروه هنوز پیامکی فرستاده نشده است.');
    expect(emptyText('', '')).toBe('هنوز پیامکی فرستاده نشده است.');
  });
});
