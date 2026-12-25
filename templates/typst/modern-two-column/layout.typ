// Wide main column for the story, narrow sidebar for scannable facts, a hairline between them.
#import "../common.typ": *

#let sidebar-types = ("skills", "languages", "links", "certifications")

#let header() = block(below: 1.5em, width: 100%, {
  if cv.personal.fullName != "" {
    block(below: 0.45em, text(size: 2.4em, weight: "bold", fill: ink, tracking: -0.015em, cv.personal.fullName))
  }
  if cv.personal.headline != none {
    block(above: 0.45em, below: 0.9em, text(size: 1.15em, weight: 600, fill: accent, cv.personal.headline))
  }
  block(above: 0.9em, line(length: 100%, stroke: 1.4pt + accent))
})

#let section-gap = 1.45em

#let section-title(label, first) = block(
  sticky: true,
  breakable: false,
  above: if first { 0em } else { section-gap },
  below: 0.75em,
  text(size: 0.9em, weight: "bold", fill: accent, tracking: 0.09em, upper(label)),
)

#let main-section(current, first) = {
  section-title(current.title, first)
  if is-compact(current.type) {
    grid(columns: (1fr, 1fr), column-gutter: 1.4em, row-gutter: 0.85em, ..current.items.map(compact-item))
  } else {
    for item in current.items { entry(item) }
  }
}

// Narrow column: everything stacks, dates sit under titles.
#let side-item(item, type) = block(breakable: false, above: 0.75em, below: 0.55em, width: 100%, {
  block(below: 0.3em, text(weight: 600, fill: ink, item.title))
  set text(size: small-size)
  if type == "links" {
    if item.url != none { block(above: 0.3em, text(fill: muted, linked(item))) }
  } else if is-compact(type) {
    if item.detail != "" { block(above: 0.3em, text(fill: faint, item.detail)) }
    rich-text(item.blocks)
  } else {
    if item.subtitle != none { block(above: 0.3em, text(fill: muted, item.subtitle)) }
    if item.period != "" { block(above: 0.3em, text(fill: faint, item.period)) }
    for fact in item.facts { block(above: 0.3em, text(fill: faint, fact)) }
    if item.url != none { block(above: 0.3em, text(fill: faint, linked(item))) }
    rich-text(item.blocks)
  }
})

// A short sidebar section moves to the next page whole, so no entry is left without its heading.
#let side-section(title, first, count, content) = block(
  above: if first { 0em } else { section-gap },
  below: 0.55em,
  breakable: count > 6,
  width: 100%,
  {
    section-title(title, true)
    content
  },
)

#let sidebar(sections, contact-word) = {
  let has-contact = cv.personal.contact.len() > 0
  if has-contact {
    side-section(contact-word, true, cv.personal.contact.len(), {
      for part in cv.personal.contact { block(above: 0.55em, below: 0.55em, text(size: small-size, part)) }
    })
  }
  for (index, current) in sections.enumerate() {
    side-section(current.title, index == 0 and not has-contact, current.items.len(), {
      for item in current.items { side-item(item, current.type) }
    })
  }
}

#let render(lang: "en", page-word: "Page", contact-word: "Contact") = {
  show: setup.with(lang: lang, page-word: page-word)

  let main = cv.sections.filter(current => not sidebar-types.contains(current.type))
  let side = cv.sections.filter(current => sidebar-types.contains(current.type))
  let flow = {
    for (index, current) in main.enumerate() { main-section(current, index == 0) }
  }

  header()

  if main.len() == 0 {
    sidebar(side, contact-word)
  } else if side.len() == 0 and cv.personal.contact.len() == 0 {
    flow
  } else {
    grid(
      columns: (1fr, 30%),
      column-gutter: 0pt,
      inset: (x, y) => if x == 0 { (right: 1.6em) } else { (left: 1.4em) },
      stroke: (x, y) => if x == 1 { (left: 0.6pt + hairline) },
      flow,
      sidebar(side, contact-word),
    )
  }
}
