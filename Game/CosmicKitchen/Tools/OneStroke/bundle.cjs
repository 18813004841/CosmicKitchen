// Run with node bundle.cjs to export the playable preview for offline use.
const fs = require('node:fs')
const path = require('node:path')

const root = path.resolve(__dirname, '../../../..')
const output = path.join(root, 'Builds/OneStroke/OneStroke.html')
const read = name => fs.readFileSync(path.join(__dirname, name), 'utf8').replace(/\r\n/g, '\n')
const embed = (file, type) => `data:${type};base64,` + fs.readFileSync(path.resolve(__dirname, file)).toString('base64')

const css = read('kitchen.css').replace(/url\(\s*(['"]?)(\.{1,2}\/[^'")]+\.png)\1\s*\)/gi,
  (_, quote, file) => `url("${embed(file, 'image/png')}")`)

let html = read('index.html')
function inline(tag, content) {
  if (!html.includes(tag)) throw new Error(`Missing tag in index.html: ${tag}`)
  html = html.replace(tag, () => content)
}
inline('<link rel="stylesheet" href="kitchen.css">', `<style>\n${css}\n</style>`)
for (const file of ['shift.js', 'crew.js', 'kitchen.js']) {
  const script = read(file).replace(/(['"])(\.{1,2}\/[^'"]+\.ogg)\1/gi,
    (_, quote, src) => `"${embed(src, 'audio/ogg')}"`)
  inline(`<script src="${file}"></script>`, `<script>\n${script}\n</script>`)
}

fs.mkdirSync(path.dirname(output), { recursive: true })
fs.writeFileSync(output, html)
console.log(output)
