import { vi } from 'vitest';

// Runs before every test file. The browser feature that lets tabs share a login (BroadcastChannel) is switched OFF by default,
// so one test's fake "tab" can never answer another test's request. The test for the feature turns it on with its own stand-in.
vi.stubGlobal('BroadcastChannel', undefined);
