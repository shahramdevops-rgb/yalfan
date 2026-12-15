// Generates an app's src/shared/api/schema.d.ts from its committed contract, openapi/<name>.json
// (ADR 0014): `node ../scripts/api-types.mjs panel` from web/panel, `... app` from web/contractor
// (ADR 0049), `... store` from web/store (ADR 0061). It calls openapi-typescript through its API
// with a proper file URL, because the CLI builds the URL from the working directory without
// escaping it and breaks on a "#" in the path.
import { mkdir, writeFile } from 'node:fs/promises';
import { pathToFileURL } from 'node:url';
import openapiTS, { astToString } from 'openapi-typescript';

const name = process.argv[2];
if (!name) {
  console.error('Name the contract: node ../scripts/api-types.mjs <panel|app|store>');
  process.exit(1);
}

const app = pathToFileURL(`${process.cwd()}/`);
const source = new URL(`openapi/${name}.json`, app);
const target = new URL('src/shared/api/schema.d.ts', app);
// The store's generated file is the only thing in its folder, so a fresh checkout has no folder yet.
await mkdir(new URL('.', target), { recursive: true });

const banner =
  `// Generated from openapi/${name}.json by web/scripts/api-types.mjs. Do not edit;\n` +
  '// the contract itself is kept equal to the API by ApiDocumentTests.\n\n';

const ast = await openapiTS(source);
await writeFile(target, banner + astToString(ast));
