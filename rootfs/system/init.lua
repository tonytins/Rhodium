-- Runs once as the system starts, before the prompt.
--
-- The kernel writes this file at every start, so change rootfs/system/init.lua
-- rather than the copy on the disk. It's stopped if it takes over 10 seconds.

print('Type "help" for a list of commands.')
