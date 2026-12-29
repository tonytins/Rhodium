-- Look up a host name's address.
-- Usage: resolve <name>
-- Needs: network
local args = require("foundation.args")

local options = args.parse({...}, {
  name = "resolve",
  summary = "Look up a host name's address.",
  arguments = { { name = "name", summary = "A host name, such as example.com." } },
})
if not options then return end

local address, problem = foundation.resolve(options.name)
if address then
  print(options.name .. ": " .. address)
else
  foundation.write("resolve: " .. problem .. "\n", "warning")
end
