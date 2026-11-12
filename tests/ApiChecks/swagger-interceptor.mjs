import { readFileSync } from 'node:fs';
import assert from 'node:assert/strict';
const source = readFileSync(new URL('../../Program.cs', import.meta.url), 'utf8');
const interceptor = source.match(/UseRequestInterceptor\("""([\s\S]*?)"""\)/)[1].trim();
// Reproduce Swashbuckle 9's normal Function constructor, which drops outer async.
const start = interceptor.indexOf('{');
const declaration = interceptor.slice(0,start);
const parameter = declaration.slice(declaration.indexOf('(')+1,declaration.lastIndexOf(')'));
const body = interceptor.slice(start+1,interceptor.lastIndexOf('}'));
const run = new Function(parameter, body);
globalThis.window = {location:{origin:'https://localhost:7058'}};
let calls=0;
globalThis.fetch=async (url, options)=>{
 assert.equal(url,'/api/Auth/csrf');
 assert.equal(options.credentials,'same-origin');
 calls++;
 return {ok:true,json:async()=>({csrfToken:'test-only-csrf'})};
};
const request={url:'https://localhost:7058/api/Auth/login',method:'POST',headers:{}};
const result=await run(request);
assert.equal(result.headers['X-CSRF-TOKEN'],'test-only-csrf');
assert.equal(calls,1);
await run({url:'https://other.example/api/Auth/login',method:'POST',headers:{}});
await run({url:'https://localhost:7058/api/Auth/csrf',method:'GET',headers:{}});
await run({url:'https://localhost:7058/courses',method:'POST',headers:{}});
assert.equal(calls,1);
globalThis.fetch=async()=>({ok:false});
await assert.rejects(()=>run(request),/CSRF/);
console.log('PASS: Swagger parser compatibility, token header, origin/method/path scope, fail-closed behavior.');
