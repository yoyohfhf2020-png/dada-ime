-- Explicit requests only. No background collection, no shell commands, no disk queue.
-- Both components are in this module so installing it leaves the user's rime.lua alone.
local M = {}
local phrases = {
  -- DADA_DICTIONARY
}
local pipe = [[\\.\pipe\]]
local function hint(ctx, text)
  if not ctx.composition:empty() then ctx.composition:back().prompt = "  ·  " .. text end
end
local function show(ctx, env, text, tag)
  ctx:set_property("dada_source", ctx.input)
  ctx:set_property("dada_value", text)
  ctx:set_property("dada_tag", tag)
  env.pending = nil
  ctx:refresh_non_confirmed_composition()
end
local function key(k, env)
  if k:release() then return 2 end
  local ctx = env.engine.context
  local keyname = k:repr()
  if keyname ~= "Control+y" then
    if keyname ~= "Control_L" and keyname ~= "Control_R" then
      env.pending = nil
      if env.active then
        ctx:set_property("dada_value", "")
        env.active = nil
      end
    end
    return 2
  end
  if not ctx:has_menu() or ctx:get_option("ascii_mode") then return 2 end
  local c = ctx:get_selected_candidate()
  if not c then return 2 end
  if c.type == "dada" then
    show(ctx,env,"","")
    env.active = nil
    return 1
  end
  if c.start ~= 0 or c._end ~= #ctx.input or #c.text > 384 then
    hint(ctx,"请选择完整短语")
    return 1
  end
  local text = c.text
  if phrases[text] then
    env.active = true
    show(ctx,env,phrases[text],"词典")
    return 1
  end
  local channel = env.engine.schema.config:get_string("dada/channel")
  if not channel or not channel:match("^DaDa_%x+$") then
    hint(ctx,"请启动达达DaDa")
    return 1
  end
  local p = env.pending
  if p and p.input == ctx.input and p.text == text and os.time()-p.time < 40 then
    -- The app creates this one-shot pipe only when a result is available.
    local f = io.open(pipe .. channel .. "_" .. p.id, "rb")
    if not f then hint(ctx,"翻译中，稍后再按 Ctrl+Y"); return 1 end
    local s = f:read(2048)
    f:close()
    env.pending = nil
    if not s or s:sub(1,1) ~= "+" or #s < 2 or #s > 1025 or s:find("%c") or not utf8.len(s) then
      hint(ctx,"翻译未完成，请检查达达DaDa")
      return 1
    end
    env.active = true
    show(ctx,env,s:sub(2),"AI")
    return 1
  end
  local f = io.open(pipe .. channel, "wb")
  if not f then hint(ctx,"请启动达达DaDa"); return 1 end
  local id = string.format("%x%08x",os.time(),math.random(1,0x7fffffff))
  local written = f:write(id,"\t",text)
  local closed = f:close()
  if written and closed then
    env.pending = {id=id, text=text, input=ctx.input, time=os.time()}
    hint(ctx,"翻译中，收到提示后再按 Ctrl+Y")
  else
    hint(ctx,"请重试")
  end
  return 1
end
function M.key(k,env)
  local ok, handled = pcall(key,k,env)
  if ok then return handled end
  return 2
end
function M.translate(stream,env)
  local ctx = env.engine.context
  local text = ctx:get_property("dada_value")
  if text and text ~= "" and ctx.input == ctx:get_property("dada_source") then
    yield(Candidate("dada",0,#ctx.input,text," " .. ctx:get_property("dada_tag")))
  end
  for cand in stream:iter() do yield(cand) end
end
return M
