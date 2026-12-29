-- Show the time, or set how far the clock is from UTC.
-- Usage: clock [offset]
-- Needs: system
local args = require("foundation.args")

local options = args.parse({...}, {
  name = "clock",
  summary = "Show the time, or set the clock's offset from UTC until the next restart. "
    .. "There's no daylight saving.",
  arguments = {
    { name = "offset", optional = true, summary = "From UTC, such as -05:00, 5:30, -5, or 0." },
  },
})
if not options then return end

if options.offset then
  local ok, problem = foundation.setUtcOffset(options.offset)
  if not ok then
    foundation.write("clock: " .. problem .. "\n", "warning")
    return
  end
  if problem then foundation.write("clock: " .. problem .. "\n", "warning") end
end

local time = foundation.time()
if not time then
  foundation.write("clock: this system has no clock.\n", "warning")
  return
end

if time.set then
  print(string.format("Time:   %s, %04d-%02d-%02d", time.text, time.year, time.month, time.day))
else
  print("Time:   unknown; the hardware clock isn't set")
end
print("Offset: " .. time.zone)
