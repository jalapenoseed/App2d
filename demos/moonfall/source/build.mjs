import { createHash } from 'node:crypto'
import { readFileSync, readdirSync, writeFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { createCanvas, loadImage } from '@napi-rs/canvas'
import { build } from 'esbuild'

process.chdir(fileURLToPath(new URL('.', import.meta.url)))
const text = path => readFileSync(path, 'utf8').replace(/\r\n/g, '\n')
const base64 = path => readFileSync(path).toString('base64')
const inputs = {}
for (const dir of ['art', 'motion', 'fxplates']) {
  for (const file of readdirSync(dir).filter(name => name.endsWith('.webp')).sort()) {
    const key = file.slice(0, -5)
    if (Object.hasOwn(inputs, key)) throw new Error('Duplicate texture ' + key)
    inputs[key] = 'data:image/webp;base64,' + base64(dir + '/' + file)
  }
}

// The HUD portrait is the first frame of the hero's idle loop.
const portrait = createCanvas(150, 150)
const idle = await loadImage('art/hero-idle.webp')
portrait.getContext('2d').drawImage(idle, 69, 1, 133, 133, 0, 0, 150, 150)
inputs.portrait = 'data:image/webp;base64,' + portrait.toBuffer('image/webp', 95).toString('base64')

const result = await build({
  entryPoints: ['game.mjs'],
  bundle: true,
  format: 'iife',
  minify: true,
  write: false,
  target: 'es2021'
})

function inject(source, token, contents) {
  const parts = source.split(token)
  if (parts.length !== 2) throw new Error('Expected exactly one ' + token + ' in template')
  return parts.join(contents)
}
let script = result.outputFiles[0].text
script = inject(script, '__FILES__', JSON.stringify(inputs))
script = inject(script, '__ICONS__', text('arenaIcons.json').trim())
script = inject(script, '__META__', text('motion/meta.json').trim())
script = script.replace(/<\/script/gi, '<\\/script')
new Function(script) // Check syntax without running browser code.

const fonts = [
  ['Display', 700, 'CormorantGaramond_700Bold'],
  ['DM', 400, 'DMSans_400Regular'],
  ['DM', 700, 'DMSans_700Bold']
].map(([family, weight, name]) =>
  '@font-face{font-family:' + family + ';font-weight:' + weight +
  ';font-display:swap;src:url(data:font/woff;base64,' +
  base64('fonts/' + name + '.woff') + ') format("woff")}'
).join('\n')
// Keep the original line endings of the two embedded font notices on all hosts.
const notices = ['cormorant-garamond-OFL.txt', 'dm-sans-OFL.txt']
  .map(file => text('fonts/' + file).replace(/\n/g, '\r\n'))
  .join('\n')
let html = inject(text('moon.html'), '/*FONTS*/', fonts)
html = inject(html, '</head>', '<script type="text/plain" id="licenses">' + notices + '</script></head>')
html = inject(html, '/*GAME*/', script)
writeFileSync('../index.html', html)
console.log('../index.html', Buffer.byteLength(html), 'bytes')
console.log('SHA-256', createHash('sha256').update(html).digest('hex'))
