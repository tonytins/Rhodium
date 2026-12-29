-- Remove files and folders.
-- Usage: rm [-r] <path...>
-- Needs: files
local args = require("foundation.args")

local options = args.parse({...}, {
  name = "rm",
  summary = "Remove files and empty folders.",
  arguments = { { name = "path", many = true } },
  options = { recursive = { short = "r", summary = "Remove folders and everything in them." } },
})
if not options then return end

for _, path in ipairs(options.path) do
  local ok, problem = foundation.files.remove(path, options.recursive)
  if not ok then foundation.write("rm: " .. problem .. "\n", "warning") end
end
