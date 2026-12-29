-- The same sums, typed.

local function type(app, keys)
  for key in keys:gmatch("%S+") do
    app:key(key)
  end
end

test.case("Enter answers", function(app)
  type(app, "1 2 / 5 Enter")
  test.equal(app:text("display"), "2.4")
end)

test.case("Either sign multiplies", function(app)
  type(app, "3 * 4 x 2 =")
  test.equal(app:text("display"), "24")
end)

test.case("Escape clears, and leaves the window open", function(app)
  type(app, "7 Escape")
  test.equal(app:text("display"), "0")
  test.equal(app:windows(), 1)
end)
