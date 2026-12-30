-- Notes: a list of notes, and the text of one. Each is a text file, saved as it's typed and called by its first line.

local files = foundation.files

local FOLDER = "/mnt/user/notes"

-- The most a list can hold, and the biggest file worth opening, in bytes.
local MOST, BIGGEST = 10000, 256 * 1024

-- How long a name can get before it's cut.
local LONGEST_NAME = 40

local window = foundation.ui.open("main.uix")

-- Each has `file`, once there's something in it to save. One that couldn't be saved keeps its text in `unsaved`, and one that's been
-- emptied keeps the name someone else gave it in `given`.
local notes = {}

-- The note that shows, what it says, and why it can't be changed, if it can't.
local current, text, problem

-- What was deleted last, until something else changes.
local gone

local function word(key, ...)
  return foundation.cst.format(1, key, ...) or key
end

local function path(file)
  return FOLDER .. "/" .. file
end

-- Lua's own classes, such as %s, take some bytes of accented letters for spaces.
local function trim(line)
  return line:match("^[ \t\r]*(.-)[ \t\r]*$")
end

local function isBlank(what)
  return not what:find("[^ \t\r\n]")
end

-- What a note's file is called: its first line, without what a disk won't take.
local function nameFor(what)
  local line = trim(what:match("[^\r\n]*[^ \t\r\n][^\r\n]*") or "")
  line = trim(line:gsub("[\1-\31/\\:*?\"<>|]", " "):gsub("  +", " "))
  local cut = utf8.offset(line, LONGEST_NAME + 1)
  if cut then line = line:sub(1, cut - 1) end
  line = line:gsub("^[. ]+", ""):gsub("[. ]+$", "")
  return line ~= "" and line or word("unnamed")
end

local function titleOf(note)
  return note.file and note.file:sub(1, -5) or note.unsaved and nameFor(note.unsaved) or word("untitled")
end

-- The first of `Milk`, `Milk 2`, and so on that's free, or is the note's already.
local function freeFile(name, own)
  local number = 1
  while true do
    local file = (number == 1 and name or word("numbered", name, tostring(number))) .. ".txt"
    if own and file:lower() == own:lower() or not files.info(path(file)) then return file end
    number = number + 1
  end
end

-- A file someone else named keeps its name.
local function isNamedFor(file, what)
  local name, base = nameFor(what), file:sub(1, -5)
  return base == name or base:match("^(.*) %d+$") == name
end

-- Writes what a note says, and gives why it couldn't. `before` is what its file says now.
local function save(note, what, before)
  if isBlank(what) then
    if note.file then
      note.given = not isNamedFor(note.file, before) and note.file:sub(1, -5) or nil
      local removed, reason = files.remove(path(note.file))
      if not removed and files.info(path(note.file)) then return reason end
    end
    note.file, note.unsaved = nil, nil
    return nil
  end

  note.unsaved = what
  local made, reason = files.mkdir(FOLDER, true)
  if not made then return reason end
  local file = note.file or freeFile(note.given or nameFor(what))
  local written, why = files.write(path(file), what)
  if not written then
    -- A full disk can leave an empty file behind.
    if not note.file then files.remove(path(file)) end
    return why
  end

  -- What it says is safe by now, so the worst a failure here can do is leave the old name.
  if note.file and isNamedFor(file, before) and not isNamedFor(file, what) then
    local better = freeFile(nameFor(what), file)
    if files.move(path(file), path(better)) then file = better end
  end
  note.file, note.unsaved = file, nil
  return nil
end

local function update()
  local isFixed = problem ~= nil or isBlank(text)
  window:setDisabled("delete", isFixed)
  window:setDisabled("deleteNote", isFixed)
  window:setDisabled("undo", not gone)
  window:setDisabled("undoDelete", not gone)
  window:setTitle(titleOf(current))
end

local function fill()
  local items = {}
  for index, note in ipairs(notes) do
    if index > MOST then break end
    items[index] = titleOf(note)
  end
  window:setItems("notes", items)
  for index, note in ipairs(notes) do
    if note == current and index <= MOST then window:setChosen("notes", index) end
  end
end

local function read(note)
  if note.unsaved or not note.file then return note.unsaved or "" end
  local info = files.info(path(note.file))
  if info and info.size > BIGGEST then return nil, word("tooBig", titleOf(note)) end
  local data, reason = files.read(path(note.file))
  if not data then return nil, word("notRead", titleOf(note), reason) end
  if not utf8.len(data) then return nil, word("notText", titleOf(note)) end
  return data
end

local function show(note, says)
  current = note
  text, problem = read(note)

  -- Emptied first, so that undoing in this one can't bring back something typed in another.
  window:setText("text", "")
  window:setText("text", text or "")
  text = window:text("text")
  window:setDisabled("text", problem ~= nil)
  window:setText("says", problem or says or word("lasts"))
  update()
end

local function indexOf(note)
  for index, other in ipairs(notes) do
    if other == note then return index end
  end
end

-- One that says nothing isn't a file yet, and there's never a need for two.
local function blank()
  for _, note in ipairs(notes) do
    if not note.file and not note.unsaved then return note end
  end
  local note = {}
  table.insert(notes, 1, note)
  return note
end

local function new()
  show(blank())
  fill()
  window:focus("text")
end

local function load()
  local kept = {}
  for _, note in ipairs(notes) do
    if note.unsaved or not note.file then kept[#kept + 1] = note end
  end
  notes = kept
  for _, entry in ipairs(files.list(FOLDER) or {}) do
    if entry.type == "file" and #entry.name > 4 and entry.name:sub(-4):lower() == ".txt" then
      local isKept = false
      for _, note in ipairs(kept) do isKept = isKept or note.file == entry.name end
      if not isKept then notes[#notes + 1] = { file = entry.name } end
    end
  end
end

window:on("text", function(event)
  local title = titleOf(current)
  local reason = save(current, event.text, text)
  text, gone = event.text, nil
  window:setText("says", reason and word("notSaved", nameFor(text), reason) or word("lasts"))
  if titleOf(current) ~= title then fill() end
  update()
end)

window:on("notes", function(event)
  if event.kind == "opened" then return window:focus("text") end
  local note = notes[event.index or 0]
  if not note then return window:setChosen("notes", indexOf(current)) end

  -- There may be room for it by now.
  local reason = note.unsaved and save(note, note.unsaved, note.unsaved)
  show(note, reason and word("notSaved", nameFor(note.unsaved), reason) or gone and word("deleted", gone.title))
  fill()
end)

local function delete()
  if problem or isBlank(text) then return end
  local index, title = indexOf(current), titleOf(current)
  if current.file then
    local removed, reason = files.remove(path(current.file))
    if not removed and files.info(path(current.file)) then
      return window:setText("says", word("notDeleted", title, reason))
    end
  end

  table.remove(notes, index)
  gone = { title = title, text = text, index = index, wasLast = #notes == 0 }
  show(notes[math.min(index, #notes)] or blank(), word("deleted", title))
  fill()

  -- Off the text, so that what's typed next can't go into a note nobody chose.
  window:focus("notes")
end

local function undo()
  if not gone then return end
  if gone.wasLast then notes = {} end
  local note = {}
  local reason = save(note, gone.text, "")
  table.insert(notes, math.min(gone.index, #notes + 1), note)
  show(note, reason and word("notSaved", gone.title, reason))
  gone = nil
  update()
  fill()
  window:focus("notes")
end

for _, name in ipairs({ "new", "newNote" }) do window:on(name, new) end
for _, name in ipairs({ "delete", "deleteNote" }) do window:on(name, delete) end
for _, name in ipairs({ "undo", "undoDelete" }) do window:on(name, undo) end

window:on("refresh", function()
  local file = current.file
  load()
  local found = indexOf(current) and current
  for _, note in ipairs(notes) do
    if file and note.file == file then found = note end
  end
  show(found or notes[1] or blank())
  fill()
end)

window:onClose(function()
  local lost
  for _, note in ipairs(notes) do lost = lost or note.unsaved end
  if not lost then return true end
  foundation.ui.alert({
    title = word("closeTitle"),
    text = word("closeText", nameFor(lost)),
    buttons = { word("close"), word("keepOpen") },
    cancel = 2,
  }, function(pressed)
    if pressed == 1 then window:close() end
  end)
  return false
end)

load()
if notes[1] then
  show(notes[1])
  fill()
  window:focus("notes")
else
  new()
end
