// ATS-friendly: one column, real text in reading order, dates flush right.
#import "../common.typ": *

#let header() = block(below: 0.4em, width: 100%, {
  if cv.personal.fullName != "" {
    block(below: 0.45em, text(size: 2.3em, weight: "bold", fill: ink, tracking: -0.01em, cv.personal.fullName))
  }
  if cv.personal.headline != none {
    block(above: 0.45em, below: 0.55em, text(size: 1.15em, fill: accent, weight: 600, cv.personal.headline))
  }
  if cv.personal.contact.len() > 0 {
    block(above: 0.55em, text(
      size: small-size,
      fill: muted,
      cv.personal.contact.map(part => box[#part]).join([#h(0.55em)#text(fill: hairline)[|]#h(0.55em)]),
    ))
  }
})

#let section-title(label) = block(sticky: true, breakable: false, above: 1.4em, below: 0.75em, width: 100%, {
  block(below: 0.4em, text(size: 0.95em, weight: "bold", fill: accent, tracking: 0.08em, upper(label)))
  block(above: 0.4em, line(length: 100%, stroke: 0.6pt + hairline))
})

#let section(current) = {
  section-title(current.title)
  if is-compact(current.type) {
    grid(
      columns: (1fr, 1fr, 1fr),
      column-gutter: 1.4em,
      row-gutter: 0.85em,
      ..current.items.map(compact-item),
    )
  } else if current.type == "links" {
    link-rows(current.items)
  } else {
    for item in current.items { entry(item) }
  }
}

#let render(lang: "en", page-word: "Page") = {
  show: setup.with(lang: lang, page-word: page-word)
  header()
  for current in cv.sections { section(current) }
}
