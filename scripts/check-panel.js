// 轻量静态校验：面板脚本语法 + README 引用的截图是否存在
// 用法：node scripts/check-panel.js
const fs = require('fs');
const path = require('path');
const root = path.resolve(__dirname, '..');

function fail(msg) { console.error('FAIL: ' + msg); process.exit(1); }

const panelPath = path.join(root, 'client', 'LlamaDesktop', 'panel', 'index.html');
const html = fs.readFileSync(panelPath, 'utf8');
const m = html.match(/<script>([\s\S]*)<\/script>/);
if (!m) fail('panel <script> block not found');
try {
  new Function(m[1]);
} catch (e) {
  fail('panel JS syntax error: ' + e.message);
}
console.log('panel JS syntax OK');

const readme = fs.readFileSync(path.join(root, 'README.md'), 'utf8');
const shots = ['docs/screenshots/chat.png', 'docs/screenshots/models.png', 'docs/screenshots/settings.png', 'docs/screenshots/env.png', 'docs/screenshots/download.png'];
for (const s of shots) {
  if (!readme.includes(s)) fail('README does not reference ' + s);
  if (!fs.existsSync(path.join(root, s))) fail('missing screenshot ' + s);
}
console.log('README screenshots OK');
