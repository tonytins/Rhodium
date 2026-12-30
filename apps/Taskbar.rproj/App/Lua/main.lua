-- Taskbar: the open windows, in the system's bar. The system keeps it running.

local desktop = foundation.desktop

local window = foundation.ui.open("main.uix")

local function refresh()
  local items = {}
  for _, open in ipairs(desktop.windows()) do
    items[#items + 1] = { name = tostring(open.id), text = open.title, icon = open.icon, front = open.front, minimized = open.minimized }
  end
  window:setItems("windows", items)
end

-- Going to the one in front would do nothing, so that puts it away instead.
window:on("windows", function(event)
  local id = tonumber(event.item)
  for _, open in ipairs(desktop.windows()) do
    if open.id == id and open.front then
      desktop.minimize(id)
      return
    end
  end
  desktop.raise(id)
end)

desktop.onChange(function(what)
  if what == "windows" then refresh() end
end)
refresh()
