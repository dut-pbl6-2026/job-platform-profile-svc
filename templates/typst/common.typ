// Shared by every layout. Every value from the CV data is a string placed as text: nothing is
// ever evaluated. Sizes are in em so the user's font size scales the whole page.

#let cv = json("/cv.json")
#let theme = (accent: "#133a6b", fontSizePt: 9.75, marginCm: 1.5) + json("/style.json")
#let accent = rgb(theme.accent)
#let ink = rgb("#111827")
#let body-ink = rgb("#1f2937")
#let muted = rgb("#4b5563")
#let faint = rgb("#6b7280")
#let hairline = rgb("#d9dde3")

#let title-size = 1.05em
#let small-size = 0.9em
#let cap-edge = 0.8em

// Droid Sans Fallback covers CJK names; it is last so it never replaces a Latin face.
#let sans = ("Inter", "Noto Sans", "Libertinus Serif", "Droid Sans Fallback")
#let serif = ("Source Serif 4", "Noto Sans", "Libertinus Serif", "Droid Sans Fallback")

// Name on the left, page number on the right, only when the CV runs over one page.
#let page-footer(page-word) = context {
  let total = counter(page).final().first()
  if total > 1 {
    set text(size: 0.8em, fill: faint)
    grid(
      columns: (1fr, auto),
      cv.personal.fullName,
      [#page-word #counter(page).get().first()/#total],
    )
  }
}

// Page, type and document metadata. The template version travels in the PDF keywords.
#let setup(lang: "en", page-word: "Page", fonts: sans, body) = {
  set document(
    title: cv.personal.fullName,
    keywords: ("template:" + cv.template.code + "@" + str(cv.template.version),),
  )
  set page(
    paper: "a4",
    margin: theme.marginCm * 1cm,
    footer: page-footer(page-word),
    footer-descent: 30%,
  )
  // Fixed line box: room for stacked Vietnamese diacritics and an even rhythm across fonts.
  set text(
    font: fonts,
    size: theme.fontSizePt * 1pt,
    lang: lang,
    fill: body-ink,
    hyphenate: false,
    top-edge: cap-edge,
    bottom-edge: -0.2em,
  )
  set par(leading: 0.4em, spacing: 0.55em, justify: false)
  set block(spacing: 0.55em)
  set list(indent: 0.1em, body-indent: 0.6em, spacing: 0.45em, marker: text(fill: faint)[•])
  body
}

#let styled-run(run) = {
  let out = [#run.text]
  if run.bold { out = strong(out) }
  if run.italic { out = emph(out) }
  out
}

#let rich-text(blocks) = {
  let bullets = ()
  for current in blocks {
    let body = current.runs.map(styled-run).join()
    if current.bullet {
      bullets.push(body)
    } else {
      if bullets.len() > 0 {
        list(..bullets)
        bullets = ()
      }
      par(body)
    }
  }
  if bullets.len() > 0 { list(..bullets) }
}

// Short entries never split; long ones may, but keep their heading with the first lines.
#let is-long(item) = {
  let letters = item.blocks.fold(0, (sum, current) => sum + current.runs.fold(0, (n, run) => n + run.text.clusters().len()))
  item.blocks.len() > 5 or letters > 420
}

#let linked(item) = link(item.url, item.urlLabel)

// Labelled facts and the link, on one quiet line.
#let extras(item) = {
  let parts = item.facts.map(fact => box[#fact])
  if item.url != none { parts.push(linked(item)) }
  if parts.len() > 0 {
    block(above: 0.35em, text(size: small-size, fill: faint, parts.join([#h(0.45em)·#h(0.45em)])))
  }
}

// A date in the small size whose baseline still matches the title beside it.
#let period-text(value) = text(
  size: small-size,
  fill: muted,
  number-width: "tabular",
  top-edge: cap-edge * 1.05 / 0.9,
  value,
)

#let title-text(value) = text(size: title-size, weight: 600, fill: ink, value)

// Title with its dates flush right, then subtitle and facts.
#let entry-head(item) = block(sticky: true, breakable: false, below: 0.45em, {
  if item.title != "" {
    block(below: 0.35em, grid(
      columns: (1fr, auto),
      column-gutter: 1.2em,
      title-text(item.title),
      period-text(item.period),
    ))
  }
  if item.subtitle != none { block(above: 0.35em, text(fill: muted, item.subtitle)) }
  extras(item)
})

#let entry(item) = {
  let content = {
    if item.title != "" or item.subtitle != none or item.url != none or item.facts.len() > 0 {
      entry-head(item)
    }
    rich-text(item.blocks)
  }
  block(above: 1.05em, below: 0.55em, breakable: is-long(item), width: 100%, content)
}

// A skill or language: name over its level.
#let compact-item(item) = block(breakable: false, width: 100%, {
  block(below: 0.3em, text(weight: 600, fill: ink, item.title))
  if item.detail != "" { block(above: 0.3em, text(size: small-size, fill: faint, item.detail)) }
  rich-text(item.blocks)
})

#let link-rows(items) = grid(
  columns: (auto, 1fr),
  column-gutter: 1.2em,
  row-gutter: 0.55em,
  ..items
    .map(item => (
      text(weight: 600, fill: ink, item.title),
      if item.url != none { text(fill: muted, linked(item)) } else { [] },
    ))
    .flatten(),
)

#let is-compact(type) = type == "skills" or type == "languages"
