local T = require("lib")
local BB = T.BB

local SIZES = { "Small", "Medium", "Large" }

-- Sections declared by a skin file and the files it includes.
local function sections(size)
	local found = {}
	local function scan(path)
		for line in T.read(path):gmatch("[^\r\n]+") do
			local name = line:match("^%[([^%]]+)%]")
			if name then found[name] = true end
			local inc = line:match("^@Include%d*=#@#(.+)$")
			if inc then scan(T.RES .. inc:gsub("\\", "/")) end
		end
	end
	scan(T.SKINS .. size .. "/" .. size .. ".ini")
	return found
end

local function shown(v, name) return v.out[name] and v.out[name].Hidden == "0" end

local function render(name, size, dt, edit)
	local s = T.state(name)
	if edit then edit(s) end
	local m = BB.model(s, s.savedAt + (dt or 0))
	return BB.render(m, size, T.ctx(), nil, 0), m
end

T.test("every meter the script sets is declared in the skin", function()
	for _, size in ipairs(SIZES) do
		local declared = sections(size)
		for _, extra in ipairs({ "Card", "Content", "Pulse", "ProbeLine", "ProbeWrap", "MeasureScript",
			"MeasureAnimation", "StyleText", "StyleShape", "StyleIcon", "StyleArt" }) do
			T.ok(declared[extra], size .. ": missing [" .. extra .. "]")
		end
		for _, name in ipairs(T.samples()) do
			local v = render(name, size)
			for meter in pairs(v.out) do
				T.ok(declared[meter], size .. "/" .. name .. ": the script sets [" .. meter .. "], not in the skin")
			end
		end
	end
end)

T.test("every sample renders in every size, options are strings, icons exist", function()
	for _, size in ipairs(SIZES) do
		for _, name in ipairs(T.samples()) do
			local v = render(name, size)
			for meter, o in pairs(v.out) do
				for k, x in pairs(o) do
					T.eq(type(x), "string", size .. "/" .. name .. " " .. meter .. "." .. k)
				end
				if o.SvgImage and o.Hidden == "0" then
					local file = o.SvgImage:gsub("^I/", "")
					T.ok(io.open(T.RES .. "Icons/" .. file, "rb"), "missing icon " .. file)
				end
			end
		end
	end
end)

T.test("Small: ring and countdown while printing", function()
	local v = render("printing", "Small")
	T.ok(shown(v, "Ring"))
	T.eq(v.out.DialPct.Text, "64%")
	T.eq(v.out.Caption.Text, "Printing")
	T.eq(v.out.Caption.StringCase, "Upper")
	T.eq(v.out.Big.Text, "1h 02m")
	T.eq(v.out.Sub.Text, "left")
	T.eq(v.out.FootTitle.Text, "Rear Dry Pod")
	T.ok(shown(v, "ActiveSpool"))
	T.eq(v.out.ActiveSpoolText.Text, "PLA Silk+ · A4")
	T.ok(not shown(v, "ArtA"), "no art in the dial while printing")
end)

T.test("Small: every state leads with what matters", function()
	local v = render("paused", "Small")
	T.eq(v.out.Reason.Text, "Filament ran out")
	T.ok(v.out.DialIcon.SvgImage:find("pause", 1, true))
	v = render("preparing", "Small")
	T.ok(v.out.DialIcon.SvgImage:find("fire", 1, true))
	T.ok(v.out.Ring.Shape4 and v.out.Ring.Shape4 ~= "", "heat ring")
	T.eq(v.out.FootDetail.Text, "Nozzle 164° → 220°")
	v = render("finished", "Small")
	T.ok(v.out.DialIcon.SvgImage:find("checkmark", 1, true))
	T.eq(v.out.Big.Text, "5m ago") -- the print that just finished is its own last job
	v = render("failed", "Small")
	T.ok(v.out.DialIcon.SvgImage:find("important", 1, true))
	v = render("failed", "Small", 0, function(s) s.canceled = true; s.tint = "#8E8E93" end)
	T.ok(v.out.DialIcon.SvgImage:find("dismiss", 1, true))
	v = render("idle", "Small")
	T.ok(shown(v, "ArtA"))
	T.eq(v.out.Temp1.Text, "27°")
	T.ok(shown(v, "Swatch4"))
	T.eq(v.out.FootDetail.Text, "Last: Benchy")
	v = render("connecting", "Small")
	T.ok(shown(v, "Spinner"))
	T.eq(v.out.FootTitle.Text, "P2S Workshop")
	v = render("unauthorized", "Small")
	T.eq(v.out.Caption.FontColor, BB.rgba(BB.C.paused, 1), "amber caption")
end)

T.test("Small: the printer's name over the footer, so two widgets tell their printers apart", function()
	for _, name in ipairs({ "printing", "preparing", "paused", "finished", "failed", "idle" }) do
		local v, m = render(name, "Small")
		T.ok(shown(v, "FootName"), name .. ": name shown")
		T.eq(v.out.FootName.Text, m.name, name)
		local below = shown(v, "Swatch1") and "Swatch1" or shown(v, "FootTitle") and "FootTitle" or "FootDetail"
		local nameY, titleY = tonumber(v.out.FootName.Y), tonumber(v.out[below].Y)
		T.ok(nameY < titleY, name .. ": above the footer")
		if shown(v, "ActiveSpool") then T.ok(tonumber(v.out.ActiveSpool.Y) + 16 <= nameY, name .. ": spool clear of it") end
	end
	local v = render("printing", "Small", 0, function(s) s.headline = s.name end)
	T.ok(not shown(v, "FootName"), "not twice when the job has no name")
	v = render("offline", "Small")
	T.ok(not shown(v, "FootName"), "offline already titles the footer with it")
	T.eq(v.out.FootTitle.Text, "P2S Workshop")
end)

T.test("Small: a finished print with no record of its end says Done", function()
	local v = render("finished", "Small", 0, function(s) s.lastJob = nil end)
	T.eq(v.out.Big.Text, "Done")
	v = render("failed", "Small", 0, function(s) s.lastJob = nil; s.strings.stoppedWord = "Gestoppt" end)
	T.eq(v.out.Big.Text, "Gestoppt")
end)

T.test("Small: a word too long for the column moves under the dial", function()
	local long = "Ошибка температуры нагревательной плиты"
	local v = render("paused", "Small", 0, function(s) s.reason = long end)
	T.ok(shown(v, "ReasonFull"), "reflowed")
	T.ok(not shown(v, "Reason"))
	T.eq(v.out.Sub.Text, "Layer 170/305")
	T.ok(not shown(v, "ActiveSpool"))
	v = render("paused", "Small", 0, function(s) s.reason = "Filament ran out" end)
	T.ok(not shown(v, "ReasonFull"))
end)

T.test("Small: a long countdown or caption shrinks, not below its floor", function()
	local v = render("printing", "Small", 0, function(s) s.strings.hoursMinutes = "{0} Std. {1} Min." end)
	local size = tonumber(v.out.Big.FontSize)
	T.ok(size < 15, "shrunk from 15 pt, got " .. size)
	T.ok(size >= 15 * 0.7 - 0.01, "not below 70 %")
	v = render("unauthorized", "Small", 0, function(s) s.headline = "ZUGANGSCODE ABGELEHNT" end)
	T.ok(tonumber(v.out.Caption.FontSize) >= 10.5 * 0.75 * 0.8 - 0.01, "caption floor 80 %")
end)

T.test("Medium: art, job, percentage, bar, finish and temperatures", function()
	local v = render("printing", "Medium")
	T.ok(shown(v, "ArtA"))
	T.ok(v.out.ArtA.ImageName:find("art-097fe53e6961850d.png", 1, true))
	T.eq(v.out.Name.Text, "P2S Workshop")
	T.eq(v.out.Status.Text, "Printing")
	T.eq(v.out.Headline.Text, "Rear Dry Pod")
	T.eq(v.out.Pct.Text, "64%")
	T.eq(v.out.Layers.Text, "170/305")
	T.ok(shown(v, "Bar"))
	T.eq(v.out.StateLine.Text, "1h 02m left")
	T.eq(v.out.Finish.Text, "Done 5:15\226\128\175PM")
	T.eq(v.out.Temp3.Text, "38°")
	T.ok(not shown(v, "Swatch1"))
end)

T.test("Medium: idle shows the loaded spools; not live shows no state dot", function()
	local v = render("idle", "Medium")
	T.ok(shown(v, "Swatch4"))
	T.eq(v.out.Line2.Text, "Last: Benchy")
	T.ok(not shown(v, "Bar"))
	v = render("offline", "Medium")
	T.ok(not shown(v, "Dot"))
	T.ok(not shown(v, "Swatch1"))
	v = render("unauthorized", "Medium")
	T.ok(v.out.HeaderIcon.SvgImage:find("key", 1, true))
	v = render("connecting", "Medium")
	T.ok(shown(v, "Spinner"))
end)

T.test("Large: tiles, AMS, footer; the info box when not live", function()
	local v = render("preparing", "Large")
	T.eq(v.out.TileValue1.Text, "164°")
	T.eq(v.out.TileTarget1.Text, "→ 220°")
	T.ok(not shown(v, "TileTarget2"), "bed at target: no arrow")
	T.eq(v.out.Tile1.ToolTipText, "Nozzle: 164° → 220°")
	T.eq(v.out.AmsTitle.Text, "AMS 2 Pro A")
	T.eq(v.out.AmsHum.Text, "16%")
	T.eq(v.out.SpoolMat4.Text, "PLA")
	T.ok(v.out.Spool4.ToolTipText:find("Gold", 1, true))
	v = render("paused", "Large")
	T.ok(v.out.FootText.Text:find("run out", 1, true))
	T.ok(v.out.FootIcon.SvgImage:find("warning", 1, true))
	v = render("idle", "Large")
	T.eq(v.out.FootText.Text, "Benchy")
	T.eq(v.out.FootRight.Text, "2h 00m ago")
	v = render("unconfigured", "Large")
	T.ok(shown(v, "InfoBox"))
	T.ok(v.out.InfoIcon.SvgImage:find("printer", 1, true))
	T.eq(v.out.InfoText.Text, "Open the app to connect your printer")
	T.ok(not shown(v, "Tile1"))
end)

T.test("each skin's window fits its card and 16 px around it", function()
	for size, d in pairs(BB.SIZES) do
		local f = assert(io.open(T.RES .. "../" .. size .. "/" .. size .. ".ini", "rb"))
		local ini = f:read("*a")
		f:close()
		local function value(key) return tonumber(ini:match("\n" .. key .. "=(%d+)")) end
		T.eq(value("CardW"), d.w, size .. " card width")
		T.eq(value("CardH"), d.h, size .. " card height")
		T.eq(value("SkinWidth"), d.w + 32, size .. " window width")
		T.eq(value("SkinHeight"), d.h + 32, size .. " window height")
	end
end)

T.test("Large: four AMS units, every spool with its percentage, clear of the footer, no spools in the top row", function()
	local function four(s)
		s.temps = { { label = "Right nozzle", value = "220°", target = "220°", color = "#FF7A4D", kind = "nozzle", side = "right" },
			{ label = "Bed", value = "55°", color = "#FFB84D", kind = "bed" },
			{ label = "Chamber", value = "31°", color = "#8CB3FF", kind = "chamber" },
			{ label = "Left nozzle", value = "30°", color = "#FF7A4D", kind = "nozzle", side = "left" } }
		s.units = {}
		for u = 1, 4 do
			local spools = {}
			for i = 1, 4 do
				spools[i] = { label = "x", grams = i ~= 4 and "790g" or nil, type = "PETG Basic", colorName = i ~= 4 and "Lake Blue" or nil, color = "#21CC6B", colors = { "#21CC6B" }, name = "PETG", amount = "1 kg",
					remain = (u * 10 + i) .. "%", fraction = 0.5, active = u == 3 and i == 2, empty = false, tooltip = "Slot" }
			end
			s.units[u] = { id = u - 1, title = "AMS 2 Pro " .. ("ABCD"):sub(u, u), humidity = (20 + u) .. "%", spools = spools,
				kind = "AMS 2 Pro", name = "Unit " .. ("ABCD"):sub(u, u), dryingValue = "Off" }
		end
	end
	for _, scene in ipairs({ "printing", "preparing", "paused", "finished", "idle", "failed" }) do
		local v = render(scene, "Large", 0, four)
		T.eq(v.out.AmsTitle.Text, "AMS 2 Pro")
		T.eq(v.out.AmsUnit.Text, "Unit A")
		T.eq(v.out.AmsDryLabel4.Text .. " " .. v.out.AmsDry4.Text, "Drying Off")
		T.eq(v.out.AmsHumLabel4.X, v.out.AmsDryLabel4.X, "the words line up")
		T.eq(v.out.AmsHum4.X, v.out.AmsDry4.X, "the values end together")
		T.ok(shown(v, "AmsDryIcon4") and shown(v, "AmsHumIcon4"), "always a sun and a drop")
		T.ok(shown(v, "Cell1") and shown(v, "Cell4"), scene .. ": units can be dragged")
		T.ok(not shown(v, "ArtA"), scene .. ": no picture")
		T.eq(v.out.TileLabel1.Text, "Left nozzle", "left nozzle first")
		T.eq(v.out.TileLabel2.Text, "Right nozzle")
		T.eq(v.out.TileLabel4.Text, "Chamber")
		T.near(tonumber(v.out.TileLabel1.X), 16 + (348 - 18) / 8, 0.1, "label centred in its tile")
		T.ok(tonumber(v.out.Tile1.Y) + 44 < tonumber(v.out.AmsTitle.Y), scene .. ": tiles overlap")
		T.ok(tonumber(v.out.SpoolCol4.Y) + 11 * 1.2 + 4 < tonumber(v.out.AmsTitle3.Y), scene .. ": rows too close")
		T.eq(v.out.AmsUnit4.Text, "Unit D")
		T.eq(v.out.AmsHum3.Text, "23%")
		T.eq(v.out.SpoolAmt16.Text, "44%")
		T.eq(v.out.SpoolCol1.Text, "Lake Blue")
		T.eq(v.out.SpoolAmt1.Text, "790g")
		if scene == "printing" then T.ok(v.out.SpoolCol10.FontColor ~= v.out.SpoolCol1.FontColor, "the spool in use is green") end
		T.eq(v.out.SpoolPct1.Text, "11%")
		T.ok(not shown(v, "SpoolPct16"), "unknown weight: the percentage alone")
		for n, o in pairs(v.out) do
			if o.FontFace and o.Hidden ~= "1" then
				T.eq(o.FontFace, v.out.Name.FontFace, scene .. " " .. n .. " font")
				T.ok(o.FontSize == v.out.Name.FontSize or o.FontSize == v.out.SpoolCol1.FontSize or n:find("^Dash") or
					n == "Pct" or n == "Layers" or n == "StateLine" or n == "Finish", scene .. " " .. n .. " size")
			end
		end
		T.eq(v.out.SpoolMat1.Text, "PETG Basic")
		T.eq(v.out.SpoolCol16.Text, "PETG Basic", "no colour name: the type alone")
		T.ok(not shown(v, "SpoolMat16"))
		T.ok(not shown(v, "Swatch1"), scene .. ": no swatches")
		if shown(v, "FootText") then
			T.ok(tonumber(v.out.SpoolMat15.Y) + 29 <= tonumber(v.out.FootText.Y), scene .. ": footer overlaps")
		end
	end
	T.ok(shown(render("idle", "Medium", 0, four), "Swatch1"), "Medium keeps its swatches")
	local v = render("idle", "Large", 0, function(s) four(s); s.units[2].drying, s.units[2].dryingValue = "11h 59m", "11h 59m" end)
	T.eq(v.out.AmsDry2.Text, "11h 59m", "drying: the time left")
	T.ok(v.out.AmsDryIcon2.SvgImage:find("sun.svg", 1, true) and v.out.AmsDryIcon2.Attribute:find("FF9F0A", 1, true), "an orange sun")
	T.eq(v.out.AmsHum2.Text, "22%", "and the humidity")
	T.ok(not v.out.AmsDryIcon3.Attribute:find("FF9F0A", 1, true) and v.out.AmsDry2.FontColor ~= v.out.AmsDry3.FontColor, "orange only on the unit that dries")
end)

T.test("Large: 7-slot AMS 3P (P3C) shows all seven spools and hides unused 8-9", function()
	local v = render("printing", "Large", 0, function(s)
		s.ams = { title = "AMS 3P", humidity = "38%" }
		s.spools = {}
		for i = 1, 7 do
			s.spools[i] = {
				label = tostring(i), color = "#21CC6B", colors = { "#21CC6B" },
				name = i == 2 and "Empty" or "PLA", amount = i == 2 and "2" or "850 g",
				fraction = i == 2 and nil or 0.85, active = i == 7, empty = i == 2,
				tooltip = "Slot " .. i,
			}
		end
	end)
	T.eq(v.out.AmsTitle.Text, "AMS 3P")
	for i = 1, 7 do
		T.ok(shown(v, "Spool" .. i), "Spool" .. i .. " shown")
		T.ok(shown(v, "SpoolMat" .. i), "SpoolMat" .. i .. " shown")
		T.ok(shown(v, "SpoolAmt" .. i), "SpoolAmt" .. i .. " shown")
	end
	T.eq(v.out.SpoolMat7.Text, "PLA")
	T.ok(not shown(v, "Spool8"), "Spool8 hidden")
	T.ok(not shown(v, "Spool9"), "Spool9 hidden")
end)

T.test("multicolour spools get a gradient; empty slots a dashed ring", function()
	local o = BB.spoolOptions({ color = "#F7B32B", colors = { "#F7B32B", "#E86F9A", "#7D6BD6" }, fraction = 0.64 }, 36)
	T.eq(o.SpoolColors, "45 | F7B32BFF ; 0 | E86F9AFF ; 0.5 | 7D6BD6FF ; 1")
	o = BB.spoolOptions({ empty = true, label = "A4" }, 36)
	T.ok(o.Shape:find("StrokeDashes", 1, true))
	T.eq(o.Shape2, "")
end)

T.test("a spool is one flat disc in its colour; only near-black gets an outline", function()
	local o = BB.spoolOptions({ color = "#F7B32B", colors = { "#F7B32B" }, fraction = 0.64 }, 26)
	T.eq(o.Shape, "Ellipse 13,13,13 | Fill Color F7B32BFF | StrokeWidth 0")
	T.eq(o.Shape2, "")
	o = BB.spoolOptions({ color = "#000000", colors = { "#000000" } }, 26)
	T.ok(o.Shape2:find("Stroke Color", 1, true), "black is outlined")
end)

T.test("ring arcs: small and large arc flags, full circle, caps", function()
	local o = BB.ringOptions(47, 47, 62, 7, 0.25, "#21CC6B")
	T.ok(o.Shape4:find("Arc 47,19.5,74.5,47,27.5,27.5,0,0,0", 1, true), o.Shape4)
	o = BB.ringOptions(47, 47, 62, 7, 0.75, "#21CC6B")
	T.ok(o.Shape4:find(",0,0,1 |", 1, true), "large arc past half")
	o = BB.ringOptions(47, 47, 62, 7, 1, "#21CC6B")
	T.ok(o.Shape4:find("^Ellipse"), "full ring")
	o = BB.ringOptions(47, 47, 62, 7, 0, "#21CC6B")
	T.eq(o.Shape2, "")
end)

T.test("user text cannot inject Rainmeter variables", function()
	local v = render("printing", "Medium", 0, function(s) s.headline = "Bracket #2 [MeasureScript]" end)
	T.eq(v.out.Headline.Text, "Bracket [\\x23]2 [\\x5B]MeasureScript]")
end)

T.test("Large: printer, job and status on one line in one size; the status is said once", function()
	local v = render("finished", "Large", 0, function(s) s.name, s.headline, s.stateLine = "H2C", "Marker Mat", s.caption end)
	for _, n in ipairs({ "Name", "Headline", "Status" }) do
		T.ok(shown(v, n), n)
		T.eq(v.out[n].FontSize, v.out.Name.FontSize)
		T.eq(v.out[n].FontFace, v.out.Name.FontFace)
		T.eq(v.out[n].Y, v.out.Name.Y)
	end
	T.ok(tonumber(v.out.Headline.X) >= tonumber(v.out.Name.X) + tonumber(v.out.Name.W), "job after the name")
	T.ok(not shown(v, "Line2"), "no second Finished")
	v = render("idle", "Large", 0, function(s) s.headline = s.caption end)
	T.ok(not shown(v, "Headline"), "idle: no second Ready")
	T.ok(shown(v, "Line2"), "idle: the last job stays")
end)

T.test("Large: the stats are one line in one size, inside the card; the job is centred", function()
	local v = render("printing", "Large", 0, function(s) s.name, s.headline, s.layers, s.finish = "H2C", "Mat", "161/284", "3:28 PM" end)
	T.ok(v.out.Pct.Text:find("%%$"))
	T.eq(v.out.Layers.Text, "Layer 161/284")
	T.eq(v.out.Finish.Text, "ETA 3:28 PM")
	T.eq(v.out.Headline.X, "190")
	T.ok(shown(v, "Dash3"))
	local right = 0
	for _, n in ipairs({ "Pct", "Layers", "StateLine", "Finish" }) do
		T.eq(v.out[n].FontSize, v.out.Pct.FontSize, n)
		T.eq(v.out[n].Y, v.out.Pct.Y, n)
		T.ok(tonumber(v.out[n].X) > right, n .. " overlaps")
		right = tonumber(v.out[n].X) + tonumber(v.out[n].W)
	end
	T.ok(right <= 364.5, "ends inside the card")
	v = render("printing", "Large", 0, function(s) s.name, s.headline = "H2C", ("Very long job name "):rep(6) end)
	T.ok(tonumber(v.out.Headline.X) - tonumber(v.out.Headline.W) / 2 >= tonumber(v.out.Name.X) + tonumber(v.out.Name.W), "clear of the name")
end)

T.done()
