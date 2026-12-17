using RadioServer.Stations;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<StationManager>();

var app = builder.Build();

app.UseStaticFiles();   // раздача index.html, player.js, style.css

// ------------------------------------------------------------------
// /stations — JSON: список станций, слушатели, текущий трек
// ------------------------------------------------------------------
app.MapGet("/stations", (StationManager mgr) => Results.Json(mgr.GetStationsInfo()));

// ------------------------------------------------------------------
// /stream/{station} — непрерывный HTTP-поток аудио (chunked)
// ------------------------------------------------------------------
app.MapGet("/stream/{station}", async (string station, HttpContext ctx,
                                       StationManager mgr, ILogger<Program> logger) =>
{
    // 1. Станция существует?
    var st = mgr.Get(station);
    if (st is null || !st.HasTracks)
    {
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;
        await ctx.Response.WriteAsJsonAsync(new { error = $"Станция '{station}' не найдена" });
        return;
    }

    // 2. Заголовки потоковой передачи
    ctx.Response.ContentType = "audio/mpeg";          // для mp3; для wav/ogg уточняется ниже
    ctx.Response.Headers["Cache-Control"] = "no-cache";
    ctx.Response.Headers["Pragma"] = "no-cache";
    ctx.Response.Headers["X-Accel-Buffering"] = "no"; // отключить буферизацию прокси
    // Content-Length НЕ устанавливается — длина потока заранее неизвестна,
    // используется Transfer-Encoding: chunked.

    // 3. Регистрация слушателя (атомарный счётчик)
    st.RegisterListener();
    logger.LogInformation("Клиент подключился к станции {Station}. Слушателей: {N}",
                          st.Id, st.Listeners);

    try
    {
        var buffer = new byte[32 * 1024]; // 32 КБ

        // 4. Цикл вещания: пока клиент на связи
        while (!ctx.RequestAborted.IsCancellationRequested)
        {
            // Текущий трек (общий указатель станции — синхронное вещание)
            var (trackIndex, trackFile) = st.CurrentTrack();
            var path = Path.Combine(st.Folder, trackFile);

            // Подбираем MIME-тип по расширению (только пока ответ не начал передаваться:
            // после первой записи байт заголовки уже «read-only»)
            if (!ctx.Response.HasStarted)
            {
                var ext = Path.GetExtension(path).ToLowerInvariant();
                ctx.Response.ContentType = ext switch
                {
                    ".mp3" => "audio/mpeg",
                    ".ogg" or ".oga" => "audio/ogg",
                    ".wav" => "audio/wav",
                    ".aac" => "audio/aac",
                    _ => "application/octet-stream"
                };
            }

            // 5. Свой FileStream на каждого клиента, читаем блоками
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                                              FileShare.Read, bufferSize: 4096,
                                              useAsync: true);

                int read;
                while ((read = await fs.ReadAsync(buffer, ctx.RequestAborted)) > 0)
                {
                    await ctx.Response.Body.WriteAsync(buffer.AsMemory(0, read),
                                                       ctx.RequestAborted);
                    // 6. Обязательно сбрасываем буфер, иначе данные будут копиться
                    await ctx.Response.Body.FlushAsync(ctx.RequestAborted);
                }
            }
            catch (IOException ex)
            {
                // Повреждённый/пропавший файл — пропускаем и берём следующий
                logger.LogWarning(ex, "Ошибка чтения файла {File}, пропускаю трек", path);
            }

            // Переходим к следующему треку плейлиста (по кругу),
            // но не более одного раза на трек
            st.AdvanceIfCurrent(trackIndex);
        }
    }
    catch (OperationCanceledException)
    {
        // Клиент закрыл вкладку/аудио — штатная ситуация
    }
    catch (IOException)
    {
        // Разрыв соединения во время записи в Response.Body
    }
    finally
    {
        // 7. Корректное отключение: снимаем слушателя, освобождаем ресурсы
        st.UnregisterListener();
        logger.LogInformation("Клиент отключился от станции {Station}. Слушателей: {N}",
                              st.Id, st.Listeners);
    }
});

app.MapGet("/", () => Results.Redirect("/index.html"));

app.Run();