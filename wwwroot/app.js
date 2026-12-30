const toast = document.querySelector("#notification")

if (toast) {
  const timeout = toast.querySelector('[role="alert"]') ? 9000 : 5500
  let timer = setTimeout(() => toast.remove(), timeout)

  toast.addEventListener("pointerenter", () => clearTimeout(timer))
  toast.addEventListener("pointerleave", () => {
    timer = setTimeout(() => toast.remove(), timeout)
  })
  toast.querySelector("button").addEventListener("click", () => {
    clearTimeout(timer)
    toast.remove()
  })
}

const directory = document.querySelector("#directory")

if (directory) {
  const rows = Array.from(directory.querySelectorAll("tbody tr"))
  const all = document.querySelector("#all")
  const toggleBlock = directory.querySelector("#toggle-block")
  const unblock = directory.querySelector("#unblock")
  const previous = document.querySelector("#previous")
  const next = document.querySelector("#next")
  const pageSize = 20
  const collator = new Intl.Collator(undefined, { sensitivity: "base", numeric: true })
  const headers = directory.querySelectorAll("th button[data-sort]")
  let page = 0

  const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "short" })

  for (const time of directory.querySelectorAll("time")) {
    const date = new Date(time.dateTime)
    time.textContent = dateFormat.format(date)
    time.title = date.toLocaleString()
  }

  function selection() {
    const count = directory.querySelectorAll("tbody input:checked").length
    const blocked = directory.querySelectorAll(
      'tbody tr[data-state="Blocked"] input:checked',
    ).length
    const allBlocked = count > 0 && blocked === count

    all.checked = count > 0 && count === rows.length
    all.disabled = rows.length === 0
    document.querySelector("#selected").textContent = count + " selected"

    toggleBlock.disabled = count === 0
    toggleBlock.value = allBlocked ? "unblock" : "block"
    toggleBlock.title = allBlocked ? "Unblock selected users" : "Block selected users"
    toggleBlock.querySelector("span").textContent = allBlocked ? "Unblock" : "Block"
    toggleBlock
      .querySelector("use")
      .setAttribute("href", allBlocked ? "/icons.svg#lock-open" : "/icons.svg#lock")
    unblock.disabled = blocked === 0
    directory.querySelector('[value="delete"]').disabled = count === 0
  }

  function render() {
    const start = page * pageSize
    const end = Math.min(start + pageSize, rows.length)
    rows.forEach((row) => (row.hidden = true))
    rows.slice(start, end).forEach((row) => (row.hidden = false))
    document.querySelector("#summary").textContent = rows.length
      ? `Showing ${start + 1}-${end} of ${rows.length} users`
      : "0 users"
    previous.disabled = page === 0
    next.disabled = end === rows.length
    selection()
  }

  function sort(button) {
    const field = button.dataset.sort
    const heading = button.closest("th")
    const descending = heading.getAttribute("aria-sort") === "ascending"
    for (const header of headers) header.closest("th").removeAttribute("aria-sort")
    heading.setAttribute("aria-sort", descending ? "descending" : "ascending")

    rows.sort((a, b) => {
      const left = a.dataset[field] || ""
      const right = b.dataset[field] || ""

      if (!left || !right) return Number(!left) - Number(!right)

      const order = field === "login" ? left.localeCompare(right) : collator.compare(left, right)

      return descending ? -order : order
    })

    directory.querySelector("tbody").append(...rows)
    page = 0

    render()
  }

  for (const header of headers) {
    header.addEventListener("click", () => sort(header))
  }

  previous.addEventListener("click", () => {
    page--
    render()
  })

  next.addEventListener("click", () => {
    page++
    render()
  })

  all.addEventListener("change", () => {
    rows.forEach((row) => (row.querySelector("input").checked = all.checked))
    selection()
  })

  directory.addEventListener("change", selection)

  const confirmation = document.querySelector("#confirm")
  const remove = document.querySelector("#remove")

  directory.addEventListener("submit", (event) => {
    const button = event.submitter

    if (!button || button === remove || !["delete", "delete-unverified"].includes(button.value))
      return

    event.preventDefault()

    const purge = button.value === "delete-unverified"
    const count = purge
      ? Number(button.dataset.count)
      : directory.querySelectorAll("tbody input:checked").length
    const target = purge ? "unverified" : "selected"
    const warning = purge
      ? "This includes blocked accounts with unverified email addresses, across all pages, regardless of selection."
      : "This action cannot be undone."
    document.querySelector("#confirm-title").textContent = purge
      ? "Delete all unverified users?"
      : "Delete selected users?"
    document.querySelector("#warning").textContent =
      `Permanently delete ${count} ${target} ${count === 1 ? "account" : "accounts"}? ${warning}` +
      (button.dataset.self === "yes" ? " Your account will also be deleted." : "")
    remove.value = button.value
    confirmation.showModal()
  })

  document.querySelector("#cancel").addEventListener("click", () => confirmation.close())

  window.addEventListener("pageshow", (event) => {
    if (event.persisted) location.reload()
  })

  render()
}
