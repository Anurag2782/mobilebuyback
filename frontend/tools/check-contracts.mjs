// Compares the TypeScript interfaces used by the website with contracts/api-shapes.json, which the backend tests generate
// from the real C# DTOs. Fails (exit code 1) if a property is missing, renamed, extra, or has a different kind/nullability.
// Run:  npm run check:contracts
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import ts from 'typescript';

const here = path.dirname(fileURLToPath(import.meta.url));
const frontendRoot = path.resolve(here, '..');
const contractFile = path.resolve(frontendRoot, '..', 'contracts', 'api-shapes.json');
const modelFiles = ['src/app/core/api.models.ts', 'src/app/admin/admin.models.ts', 'src/app/admin/management.models.ts'];

const contract = JSON.parse(fs.readFileSync(contractFile, 'utf8'));
const interfaces = new Map();   // name -> { typeParams: string[], members: Map<string, TypeNode> }
const aliases = new Map();      // name -> TypeNode

for (const rel of modelFiles) {
  const source = ts.createSourceFile(rel, fs.readFileSync(path.join(frontendRoot, rel), 'utf8'), ts.ScriptTarget.Latest, true);
  source.forEachChild(node => {
    if (ts.isInterfaceDeclaration(node)) {
      const members = new Map();
      for (const m of node.members) if (ts.isPropertySignature(m) && m.type) members.set(m.name.getText(source), { type: m.type, optional: !!m.questionToken, source });
      interfaces.set(node.name.text, { typeParams: (node.typeParameters ?? []).map(p => p.name.text), members });
    } else if (ts.isTypeAliasDeclaration(node)) {
      aliases.set(node.name.text, { type: node.type, source });
    }
  });
}

/** Turns a TypeScript type into the same descriptor language the C# side writes (number, string?, array:Name, enum ...). */
function describe(node, source, typeParams) {
  let nullable = false;
  if (ts.isUnionTypeNode(node)) {
    const isNull = t => t.kind === ts.SyntaxKind.LiteralType && t.literal.kind === ts.SyntaxKind.NullKeyword;
    const rest = node.types.filter(t => !isNull(t));
    nullable = rest.length !== node.types.length;
    if (rest.length === 1) return describe(rest[0], source, typeParams) + (nullable ? '?' : '');
    if (rest.every(t => ts.isLiteralTypeNode(t))) return 'enum' + (nullable ? '?' : '');     // 'A' | 'B'
    return 'other:' + node.getText(source);
  }
  switch (node.kind) {
    case ts.SyntaxKind.NumberKeyword: return 'number';
    case ts.SyntaxKind.StringKeyword: return 'string';
    case ts.SyntaxKind.BooleanKeyword: return 'boolean';
  }
  if (ts.isArrayTypeNode(node)) return 'array:' + describe(node.elementType, source, typeParams).replace(/\?$/, '');
  if (ts.isTypeReferenceNode(node)) {
    const name = node.typeName.getText(source);
    if (typeParams.includes(name)) return '*';
    if (interfaces.has(name)) return 'object:' + name;
    if (aliases.has(name)) {
      const a = aliases.get(name);
      return describe(a.type, a.source, []);
    }
    return 'other:' + name;
  }
  return 'other:' + node.getText(source);
}

/** SavePricingSettings is declared as Omit<PricingSettings, 'pricingVersion'>. */
function membersOf(name) {
  if (name === 'SavePricingSettings') {
    const base = interfaces.get('PricingSettings');
    return { typeParams: [], members: new Map([...base.members].filter(([k]) => k !== 'pricingVersion')) };
  }
  const alias = aliases.get(name);                    // e.g. type SavePickupSettings = PickupSettings
  if (alias && ts.isTypeReferenceNode(alias.type)) {
    const target = alias.type.typeName.getText(alias.source);
    if (interfaces.has(target)) return interfaces.get(target);
  }
  return interfaces.get(name);
}

const problems = [];
let checked = 0;
for (const [name, expected] of Object.entries(contract)) {
  const iface = membersOf(name);
  if (!iface) { problems.push(`${name}: no TypeScript interface with this name was found`); continue; }
  checked++;
  const actual = {};
  for (const [prop, m] of iface.members) actual[prop] = describe(m.type, m.source, iface.typeParams) + (m.optional && !String(describe(m.type, m.source, iface.typeParams)).endsWith('?') ? '?' : '');
  for (const prop of Object.keys(expected)) {
    if (!(prop in actual)) problems.push(`${name}.${prop}: the API sends it but the TypeScript interface does not declare it`);
    else if (actual[prop] !== expected[prop] && !(expected[prop] === 'array:*' && actual[prop].startsWith('array:')))
      problems.push(`${name}.${prop}: API says "${expected[prop]}" but TypeScript says "${actual[prop]}"`);
  }
  for (const prop of Object.keys(actual)) if (!(prop in expected)) problems.push(`${name}.${prop}: declared in TypeScript but the API does not send/accept it`);
}

const notChecked = [...interfaces.keys()].filter(n => !(n in contract));
if (problems.length) {
  console.error(`CONTRACT MISMATCH (${problems.length}):\n - ` + problems.join('\n - '));
  process.exit(1);
}
console.log(`OK: ${checked} types match the backend contract.`);
if (notChecked.length) console.log(`(Not covered by the contract: ${notChecked.join(', ')})`);
