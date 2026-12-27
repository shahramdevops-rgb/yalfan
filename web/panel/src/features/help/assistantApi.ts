import { unwrap } from '@yalfan/shared/api/request';
import { api } from '../../shared/api/client';
import type { components } from '../../shared/api/schema';

export type HowToAnswer = components['schemas']['HowToAnswer'];

/**
 * The how-to's assistant (ADR 0092): whether there is one, and a question to it. The model runs outside the workshop
 * and each question is paid for, so nothing is asked before its button is pressed.
 */
export const assistantApi = {
  status: () => unwrap(api.GET('/panel/assistant')),
  ask: (question: string) => unwrap(api.POST('/panel/assistant/questions', { body: { question } })),
};

export const assistantKey = ['assistant'] as const;

/** An answer by its question, so coming back to the how-to from a piece shows it again and pays for nothing. */
export const answerKey = (question: string) => ['assistant', 'answer', question] as const;
