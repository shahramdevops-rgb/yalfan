// `npm run start` after `npm run build`: the built store on this machine, from the same server its
// image runs (deploy/store/Dockerfile, ADR 0062), Next.js's standalone one, since `next start` does
// not serve that build. On the port of `npm run dev` and this machine only, with the API run from
// the host unless YALFAN_API_URL names another, as in development (ADR 0061 point 13).
process.env.PORT ??= '5175';
// Git Bash sets HOSTNAME to the computer's name, where the server would otherwise listen.
process.env.HOSTNAME = 'localhost';
process.env.YALFAN_API_URL ??= 'http://localhost:5080';
await import('./.next/standalone/store/server.js');
