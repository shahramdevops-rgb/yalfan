import type { SessionState as SharedSessionState } from '@yalfan/shared/session/sessionStore';
import type { components } from '../api/schema';

/** The app's session: a contractor, from the app's API document (ADR 0046, ADR 0049). */
export type UserSummary = components['schemas']['UserSummary'];
export type SessionResponse = components['schemas']['SessionResponse'];
export type SessionState = SharedSessionState<UserSummary>;
