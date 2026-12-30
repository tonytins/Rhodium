-- Notes: deleting, and changing your mind.

local FOLDER = "/mnt/user/notes/"

local function start(app)
  for _, name in ipairs({ "One", "Two", "Three" }) do
    app:press("new")
    app:type(name)
  end
end

test.case("Deletes without asking, and brings it back where it was", function(app)
  start(app)
  app:choose("notes", "Two")
  app:press("delete")
  test.equal(app:windows(), 1)
  test.equal(app:text("says"), "Deleted Two.")
  test.equal(app:chosen("notes"), "One")
  test.equal(app:read(FOLDER .. "Two.txt"), nil)

  -- Looking at another isn't changing anything.
  app:choose("notes", "Three")
  test.equal(app:text("says"), "Deleted Two.")
  app:press("undo")
  test.equal(table.concat(app:items("notes"), ","), "Three,Two,One")
  test.equal(app:chosen("notes"), "Two")
  test.equal(app:read(FOLDER .. "Two.txt"), "Two")
  test.expect(app:disabled("undo"))
  test.equal(app:text("says"), "Notes last until Rhodium restarts.")
end)

test.case("Once something else is typed, it's gone", function(app)
  start(app)
  app:press("deleteNote")
  app:fill("text", "Two more")
  test.expect(app:disabled("undo"))
  test.expect(app:disabled("undoDelete"))
end)

test.case("What's typed after deleting doesn't go into the next note", function(app)
  start(app)
  app:key("Ctrl+d")
  app:type("x")
  test.equal(app:read(FOLDER .. "Two.txt"), "Two")
end)

test.case("Deletes the last one, and undoes that too", function(app)
  app:type("Only")
  app:key("Ctrl+d")
  test.equal(table.concat(app:items("notes"), ","), "New Note")
  test.expect(app:disabled("delete"))
  app:key("Ctrl+Shift+D")
  test.equal(table.concat(app:items("notes"), ","), "Only")
  test.equal(app:text("text"), "Only")
end)

test.case("Undoing keeps both when the name has been taken since", function(app)
  start(app)
  app:press("delete")
  app:write(FOLDER .. "Three.txt", "Another")
  app:press("undo")
  test.equal(app:chosen("notes"), "Three 2")
  test.equal(app:read(FOLDER .. "Three.txt"), "Another")
end)

test.case("Finds one by its first letter", function(app)
  start(app)
  app:choose("notes", "One")
  app:key("t")
  test.equal(app:text("text"), "Three")
  app:key("t")
  test.equal(app:text("text"), "Two")
end)
