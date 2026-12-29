-- Dock with a couple of apps for it to show, written for the tests.

local function add(app, name)
  local folder = "/mnt/user/apps/" .. name .. ".app/Contents/"
  app:write(folder .. "Info.xml", '<App version="1"><Info identifier="dev.example.' .. name:lower() .. '" name="' .. name .. '"/></App>')
  app:write(folder .. "Lua/main.lua", 'foundation.ui.open("main.uix")')
  app:write(folder .. "Resources/main.uix", '<Interface><Window width="100" height="50"/></Interface>')
end

local function shelf(app)
  return table.concat(app:items("shelf"), ", ")
end

-- Opening something is one of the things Dock hears of.
local function start(app, ...)
  for _, name in ipairs({ ... }) do add(app, name) end
  app:command("open " .. ...)
end

test.case("Shows every app but itself, by name", function(app)
  test.equal(shelf(app), "")
  start(app, "Pear", "apple", "Banana")
  test.equal(shelf(app), "apple, Banana, Pear")
end)

test.case("Opens an app, and brings it forward the next time", function(app)
  start(app, "Pear", "Apple")
  app:open("shelf", "Apple")
  test.equal(app:title(), "Apple")
  test.equal(app:windows(), 2)

  app:open("shelf", "Pear")
  test.equal(app:title(), "Pear")
  test.equal(app:windows(), 2)
end)

test.case("Shows a minimized window until it's back", function(app)
  start(app, "Pear")
  app:key("Ctrl+m")
  test.equal(shelf(app), "Pear, Pear")
  test.equal(app:windows(), 1)

  app:open("shelf", "Pear")
  test.equal(app:title(), "Pear")
  test.equal(shelf(app), "Pear")
end)

test.case("Forgets a minimized window whose app closes", function(app)
  start(app, "Pear")
  app:key("Ctrl+m")
  app:command("close Pear")
  test.equal(shelf(app), "Pear")
  test.equal(app:windows(), 0)
end)
