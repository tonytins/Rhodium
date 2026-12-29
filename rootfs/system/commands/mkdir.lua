-- Make folders.
-- Usage: mkdir [-p] <folder...>
-- Needs: files
local args = require("foundation.args")

local options = args.parse({...}, {
  name = "mkdir",
  summary = "Make folders.",
  arguments = { { name = "folder", many = true } },
  options = { parents = { short = "p", summary = "Make missing folders above it too, and accept one that exists." } },
})
if not options then return end

for _, folder in ipairs(options.folder) do
  local ok, problem = foundation.files.mkdir(folder, options.parents)
  if not ok then foundation.write("mkdir: " .. problem .. "\n", "warning") end
end
