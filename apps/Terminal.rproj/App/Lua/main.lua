-- Terminal: a shell in a window. The system runs the commands, and the text area shows them. This joins the two.

local HOME = "/mnt/user"

-- How much of what's pasted the question shows.
local SHOWN_LINES, SHOWN_LETTERS = 5, 60

local function word(key, ...)
  return foundation.cst.format(1, key, ...) or key
end

-- What a line runs, without what it's given.
local function commandIn(line)
  return line:match('^%s*"([^"]*)"') or line:match("^%s*(%S+)")
end

local function linesOf(text)
  local lines = {}
  for line in (text .. "\n"):gmatch("(.-)\n") do lines[#lines + 1] = line end
  return lines
end

local function preview(lines)
  local shown = {}
  for index = 1, math.min(#lines, SHOWN_LINES) do
    local line = lines[index]
    local cut = utf8.offset(line, SHOWN_LETTERS + 1)
    shown[index] = cut and cut <= #line and line:sub(1, cut - 1) .. "…" or line
  end
  if #lines > SHOWN_LINES then shown[#shown + 1] = "…" end
  return table.concat(shown, "\n")
end

local function open(folder)
  local window = foundation.ui.open("main.uix", { title = folder })
  local shell

  -- Lines that were pasted and haven't had their turn.
  local waiting = {}

  -- The command that's running, or ran last.
  local command

  local function typed() return window:text("screen") end
  local function setTyped(text) window:setText("screen", text) end
  local function print(text, role) window:append("screen", text .. "\n", role) end

  local function prompt()
    window:setTitle(shell:folder())
    window:setDisabled("stop", true)
    window:append("screen", {
      { text = shell:folder(), role = "folder" },
      { text = "> ", role = "secondaryText" },
    })
  end

  local function close()
    shell:close()
    window:close()
  end

  -- Enters a line at the prompt, and gives whether it's running. A line that isn't leaves a new prompt.
  local function enter(line)
    print(line)
    command = commandIn(line)
    if not command then
      prompt()
      return false
    end
    local isRunning, problem = shell:run(line)
    if not isRunning then
      print(problem:sub(1, 1):upper() .. problem:sub(2) .. ".", "warning")
      prompt()
      return false
    end
    window:setTitle(shell:folder() .. ": " .. command)
    window:setDisabled("stop", false)
    return true
  end

  local function run(lines)
    table.move(lines, 1, #lines, #waiting + 1, waiting)
    while #waiting > 0 and not shell:running() do
      local line = table.remove(waiting, 1)
      if commandIn(line) == "exit" then return close() end
      enter(line)
    end
  end

  local function stop()
    waiting = {}
    shell:stop()
  end

  shell = foundation.openShell({
    folder = folder,
    onOutput = function(parts) window:append("screen", parts) end,
    onClear = function() window:clear("screen") end,
    onDone = function(wasStopped)
      if wasStopped then waiting = {} end
      if not wasStopped and #waiting == 0 and not window:isInFront() then
        foundation.notify(word("finished", command))
      end
      prompt()
      run({})
    end,
  })

  local keys = {
    Up = function(text)
      local line = shell:older(text)
      if line then setTyped(line) end
    end,
    Down = function()
      local line = shell:newer()
      if line then setTyped(line) end
    end,
    Tab = function(text)
      local line, choices = shell:complete(text)
      if #choices > 0 then
        print(text)
        local parts = {}
        for index, choice in ipairs(choices) do
          parts[#parts + 1] = choice
          parts[#parts + 1] = { text = index < #choices and "  " or "\n" }
        end
        window:append("screen", parts)
        prompt()
      end
      setTyped(line)
    end,
    ["Ctrl+C"] = function(text)
      print(text)
      setTyped("")
      prompt()
    end,
  }

  -- What's typed while a command runs stays there until it's done.
  window:on("screen", function(event)
    if event.kind == "submitted" and not shell:running() then
      setTyped("")
      run({ event.text })
    elseif event.kind == "key" and shell:running() then
      if event.key == "Escape" or event.key == "Ctrl+C" then stop() end
    elseif event.kind == "key" and keys[event.key] then
      keys[event.key](event.text)
    elseif event.kind == "pasted" then
      local lines = linesOf(event.text)
      foundation.ui.alert({
        title = word("pasteTitle", #lines),
        text = word("pasteText") .. "\n\n" .. preview(lines),
        buttons = { word("paste"), word("cancel") },
        cancel = 2,
      }, function(button)
        if button ~= 1 then return end
        lines[1] = typed() .. lines[1]
        setTyped("")
        run(lines)
      end)
    end
  end)

  window:on("newWindow", function() open(shell:folder()) end)
  window:on("stop", stop)
  window:on("clear", function()
    window:clear("screen")
    if not shell:running() then prompt() end
  end)

  window:onClose(function()
    local line = shell:running()
    if not line then
      shell:close()
      return true
    end
    foundation.ui.alert({
      title = word("closeTitle"),
      text = word("closeText", commandIn(line)),
      buttons = { word("close"), word("cancel") },
      cancel = 2,
    }, function(button)
      if button == 1 then close() end
    end)
    return false
  end)

  local version = foundation.version()
  print(version.name .. " " .. version.version)
  print(word("hint"), "secondaryText")
  prompt()
  window:focus("screen")
end

open(HOME)
