-- Taskbar with a couple of apps whose windows it can show, written for the tests.

local function start(app, ...)
  for _, name in ipairs({ ... }) do
    local folder = "/mnt/user/apps/" .. name .. ".app/Contents/"
    app:write(folder .. "Info.xml", '<App version="1"><Info identifier="dev.example.' .. name:lower() .. '" name="' .. name .. '"/></App>')
    app:write(folder .. "Lua/main.lua", 'foundation.ui.open("main.uix", { title = "' .. name .. '" })')
    app:write(folder .. "Resources/main.uix", '<Interface><Window width="100" height="50"/></Interface>')
    app:command("open " .. name)
  end
end

local function windows(app)
  return table.concat(app:items("windows"), ", ")
end

test.case("Shows the open windows, in the order they were opened", function(app)
  test.equal(windows(app), "")
  start(app, "Pear", "Apple")
  test.equal(windows(app), "Pear, Apple")
end)

test.case("Goes to a window, and leaves the order alone", function(app)
  start(app, "Pear", "Apple")
  app:open("windows", "Pear")
  test.equal(app:title(), "Pear")
  test.equal(windows(app), "Pear, Apple")
end)

test.case("Minimizes the window in front, and brings it back", function(app)
  start(app, "Pear", "Apple")
  app:open("windows", "Apple")
  test.equal(app:title(), "Pear")
  test.equal(windows(app), "Pear, Apple")

  app:open("windows", "Apple")
  test.equal(app:title(), "Apple")
end)

test.case("Forgets a window that closes", function(app)
  start(app, "Pear", "Apple")
  app:key("Ctrl+w")
  test.equal(windows(app), "Pear")
  app:command("close Pear")
  test.equal(windows(app), "")
end)
