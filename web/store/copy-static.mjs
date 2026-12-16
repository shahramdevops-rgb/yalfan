// Run after every `npm run build` (postbuild): Next.js leaves the built files (scripts, styles, faces)
// out of its standalone server, for a CDN to serve; the store's server sends them itself, so they are
// copied into it here, once for this machine's `npm run start` and the image alike (ADR 0062).
import { cpSync } from 'node:fs';

cpSync('.next/static', '.next/standalone/store/.next/static', { recursive: true });
