import type { SessionState as SharedSessionState } from '@yalfan/shared/session/sessionStore';
import type { components } from '../api/schema';

/** The panel's session: a staff user, from the panel's API document (ADR 0012). */
export type UserSummary = components['schemas']['UserSummary'];
export type SessionResponse = components['schemas']['SessionResponse'];
export type SessionState = SharedSessionState<UserSummary>;
