import { copyFileSync, readFileSync, writeFileSync } from "node:fs"

const inter = "node_modules/@fontsource-variable/inter"
const lucide = "node_modules/lucide-static"
copyFileSync(inter + "/files/inter-latin-wght-normal.woff2", "wwwroot/inter.woff2")
copyFileSync(inter + "/LICENSE", "wwwroot/inter-license.txt")
copyFileSync(lucide + "/LICENSE", "wwwroot/lucide-license.txt")

const icons = [
  "mail",
  "lock",
  "arrow-right",
  "circle-check",
  "x",
  "circle-alert",
  "log-out",
  "lock-open",
  "trash-2",
  "arrow-down",
  "chevron-left",
  "chevron-right",
  "mail-x",
]

const symbols = icons.map((name) => {
  const svg = readFileSync(lucide + "/icons/" + name + ".svg", "utf8")
  const body = svg.slice(svg.indexOf(">", svg.indexOf("<svg")) + 1, svg.indexOf("</svg>"))

  return `<symbol id="${name}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">${body}</symbol>`
})

writeFileSync(
  "wwwroot/icons.svg",
  `<svg xmlns="http://www.w3.org/2000/svg">${symbols.join("")}</svg>`,
)
