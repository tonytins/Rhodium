-- Show the free space where a folder is stored.
-- Usage: df [folder]
-- Needs: files
local args = require("foundation.args")

local options = args.parse({...}, {
  name = "df",
  summary = "Show the free space where a folder is stored.",
  arguments = { { name = "folder", optional = true } },
})
if not options then return end

local function size(bytes)
  if bytes >= 1024 * 1024 then return string.format("%.1f MiB", bytes / (1024 * 1024)) end
  if bytes >= 1024 then return string.format("%.1f KiB", bytes / 1024) end
  return bytes .. " bytes"
end

local folder = options.folder or "."
local space, problem = foundation.files.space(folder)
if not space then
  foundation.write("df: " .. problem .. "\n", "warning")
  return
end
print(string.format("%s: %s free of %s", foundation.files.resolve(folder), size(space.free), size(space.total)))
