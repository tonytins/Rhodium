-- Sampler: tries out what no built-in app uses yet.

local escapes = 0

local function open()
  local window = foundation.ui.open("main.uix")

  local function ask()
    foundation.ui.alert({
      title = "Delete the shape?",
      text = "It can't be undone.",
      buttons = { "Delete", "Cancel" },
      cancel = 2,
    }, function(button)
      window:setText("last", button == 1 and "Deleted." or "Kept.")
      if button == 1 then window:setText("chosen", "None") end
    end)
  end

  for _, shape in ipairs({ "circle", "triangle", "square", "hexagon", "none" }) do
    window:on(shape, function()
      for _, other in ipairs({ "circle", "triangle", "square", "hexagon", "none" }) do
        window:setChecked(other, other == shape)
      end
      window:setText("chosen", shape:sub(1, 1):upper() .. shape:sub(2))
    end)
  end

  local loud = false
  window:on("loud", function()
    loud = not loud
    window:setChecked("loud", loud)
    window:setText("last", loud and "LOUD" or "Quiet")
  end)
  window:setDisabled("off", true)

  window:on("escape", function()
    escapes = escapes + 1
    window:setText("last", "Escapes that reached the window: " .. escapes)
  end)
  window:on("new", open)
  window:on("ask", ask)
  window:on("ask2", ask)
  window:on("crash", function() error("failed on purpose") end)
end

open()
