// Academic: serif, a centred masthead and every date in one left-hand column.
#import "../common.typ": *

#let date-column = 9.2em
#let gutter = 1.2em

#let header() = block(below: 0.6em, width: 100%, align(center, {
  if cv.personal.fullName != "" {
    block(below: 0.45em, text(size: 2.2em, weight: 600, fill: ink, cv.personal.fullName))
  }
  if cv.personal.headline != none {
    block(above: 0.45em, below: 0.55em, text(size: 1.1em, style: "italic", fill: muted, cv.personal.headline))
  }
  if cv.personal.contact.len() > 0 {
    block(above: 0.55em, text(
      size: small-size,
      fill: muted,
      cv.personal.contact.map(part => box[#part]).join([#h(0.5em)·#h(0.5em)]),
    ))
  }
}))

#let section-title(label) = block(sticky: true, breakable: false, above: 1.4em, below: 0.75em, width: 100%, {
  block(below: 0.4em, text(size: 0.95em, weight: 600, fill: accent, tracking: 0.11em, upper(label)))
  block(above: 0.4em, line(length: 100%, stroke: 0.5pt + ink))
})

// A row of the two-column page: the date (or a label) on the left, content on the right.
#let row(left, content, breakable: false) = block(
  above: 0.95em,
  below: 0.55em,
  breakable: breakable,
  width: 100%,
  grid(columns: (date-column, 1fr), column-gutter: gutter, left, content),
)

#let academic-entry(item) = row(
  breakable: is-long(item),
  period-text(item.period),
  {
    block(sticky: true, breakable: false, below: 0.45em, {
      if item.title != "" { block(below: 0.35em, title-text(item.title)) }
      if item.subtitle != none { block(above: 0.35em, text(style: "italic", fill: muted, item.subtitle)) }
      extras(item)
    })
    rich-text(item.blocks)
  },
)

// Skills and languages sit in two aligned columns beside the date column.
#let compact-grid(items) = row(breakable: items.len() > 8, [], grid(
  columns: (1fr, 1fr),
  column-gutter: gutter,
  row-gutter: 0.55em,
  ..items.map(item => block(breakable: false, {
    text(weight: 600, fill: ink, item.title)
    if item.detail != "" [ #text(size: small-size, fill: muted)[(#item.detail)]]
    rich-text(item.blocks)
  })),
))

#let section(current) = {
  section-title(current.title)
  if is-compact(current.type) {
    compact-grid(current.items)
  } else if current.type == "links" {
    for item in current.items {
      row(
        text(size: small-size, fill: muted, item.title),
        if item.url != none { linked(item) },
      )
    }
  } else if current.type == "summary" {
    for item in current.items { rich-text(item.blocks) }
  } else {
    for item in current.items { academic-entry(item) }
  }
}

#let render(lang: "en", page-word: "Page") = {
  show: setup.with(lang: lang, page-word: page-word, fonts: serif)
  header()
  for current in cv.sections { section(current) }
}
