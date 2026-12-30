/** A day as the Persian pages say it, by the workshop's own clock: «۹ دی ۱۴۰۵». */
const day = new Intl.DateTimeFormat('fa-IR-u-ca-persian', { dateStyle: 'long', timeZone: 'Asia/Tehran' });

export const dayIn = (moment: string): string => day.format(new Date(moment));
