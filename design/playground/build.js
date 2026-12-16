// Inlines the playground's scripts into one page: design/playground.html.
//   node design/playground/build.js
'use strict';
const fs = require('fs');
const path = require('path');

const dir = __dirname;
let page = fs.readFileSync(path.join(dir, 'page.html'), 'utf8');
for (const name of ['spec', 'ui', 'render', 'main']) {
  const src = fs.readFileSync(path.join(dir, name + '.js'), 'utf8');
  if (src.includes('</script')) throw new Error(name + '.js contains </script');
  page = page.replace(`/* @${name} */`, () => src);
}
const out = path.join(dir, '..', 'playground.html');
fs.writeFileSync(out, page);
console.log(out, Math.round(page.length / 1024) + ' KB');
