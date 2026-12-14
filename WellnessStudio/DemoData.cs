namespace WellnessStudio;

/// <summary>
/// Başlangıç verisi (CreateStarter) ve sunum için gerçekçi Türkçe demo veri (Create, Ayarlar > "Demo veriyi yükle"):
/// 4 kullanıcı, 6 cihaz, 25 danışan,
/// paket/üyelik şablonları, son 90 günün seans geçmişi (paket satışları ve ödemelerle birlikte)
/// ve son / önümüzdeki 6 günün randevuları.
/// Rastgelelik sabit bir tohumla (seed) üretilir: her kurulumda aynı veri oluşur.
/// Tarihler "bugün"e göredir: grafikler her zaman son aylarda dolu görünür.
/// </summary>
public static class DemoData
{
    private const int Seed = 20261212;
    private const int HistoryDays = 90;

    private static readonly string[,] Names =
    {
        { "Ayşe", "Yılmaz" }, { "Mehmet", "Kaya" }, { "Zeynep", "Demir" }, { "Can", "Öztürk" }, { "Elif", "Şahin" },
        { "Burcu", "Çelik" }, { "Emre", "Arslan" }, { "Selin", "Koç" }, { "Deniz", "Kurt" }, { "Merve", "Aydın" },
        { "Oğuz", "Yıldız" }, { "İpek", "Erdoğan" }, { "Kerem", "Polat" }, { "Defne", "Aksoy" }, { "Ceren", "Güneş" },
        { "Barış", "Tekin" }, { "Ece", "Özdemir" }, { "Tolga", "Karaca" }, { "Gizem", "Uçar" }, { "Arda", "Bulut" },
        { "Nazlı", "Şimşek" }, { "Kaan", "Doğan" }, { "Melis", "Ateş" }, { "Sinem", "Kılıç" }, { "Umut", "Aslan" },
    };

    // Onamı eksik (yeni kayıt olmuş) danışanların sıra numaraları
    private static readonly int[] MissingConsent = { 3, 11, 22 };

    private static readonly string[] GoalTexts =
    {
        "Haftada 2 kez düzenli seans",
        "Uyku saatlerini düzenli takip etmek",
        "Her sabah 5 dakika nefes rutini",
        "Soğuk küvette 3 dakikaya ulaşmak",
        "Antrenman sonrası rahatlama rutini oluşturmak",
        "Ayda 8 seansı tamamlamak",
    };

    /// <summary>
    /// İLK AÇILIŞ (veri dosyası yok): danışan ve randevu listesi BOŞ başlar.
    /// Giriş yapılabilsin ve stüdyo çalışabilsin diye personel hesapları, cihazlar ve satış şablonları oluşturulur.
    /// </summary>
    public static StudioData CreateStarter()
    {
        var data = new StudioData();

        data.Settings.StudioName = "Lumen Wellness Studio";
        data.Settings.KioskPinHash = Passwords.Hash("1234");

        AddUser(data, "Dila Atak", "admin", "admin123", UserRole.Admin);
        AddUser(data, "Elif Kaya", "resepsiyon", "resepsiyon123", UserRole.Reception);
        AddUser(data, "Deniz Arslan", "terapist", "terapist123", UserRole.Therapist);
        AddUser(data, "Burak Şahin", "terapist2", "terapist123", UserRole.Therapist);

        AddTemplates(data);
        AddDevices(data);
        return data;
    }

    /// <summary>
    /// DEMO VERİ (Ayarlar > "Demo veriyi yükle"): başlangıç verisine ek olarak 25 danışan, 90 günlük geçmiş ve
    /// önümüzdeki günlerin randevuları. Aynı tohumla (Seed) üretildiği için her seferinde aynı veri çıkar.
    /// </summary>
    public static StudioData Create(DateTime now)
    {
        var rng = new Random(Seed);
        var today = DateOnly.FromDateTime(now);
        var data = CreateStarter();
        AddServiceHistory(data, now);

        var usedPhones = new HashSet<string>();
        for (int i = 0; i < Names.GetLength(0); i++)
        {
            var client = CreateClient(data, rng, i, now, today, usedPhones);
            data.Clients.Add(client);

            if (!MissingConsent.Contains(i))
                AddHistory(data, client, rng, i, now, today);
        }

        AddAppointments(data, now);
        return data;
    }

    /// <summary>
    /// Stüdyonun cihazları. Sauna ve soğuk küvet eşlidir: sauna randevusu soğuk küveti de doldurur.
    /// Aşama 2'den kalan (cihazsız) veri dosyaları açılırken de bu metot çağrılır (StudioStore).
    /// </summary>
    public static void AddDevices(StudioData data)
    {
        Device Add(string name, DeviceType type)
        {
            var device = new Device { Id = data.NextId(), Name = name, Type = type };
            data.Devices.Add(device);
            return device;
        }

        Add("Red Light 1", DeviceType.RedLightPanel);
        Add("Red Light 2", DeviceType.RedLightPanel);
        var sauna = Add("Sauna", DeviceType.Sauna);
        var cold = Add("Soğuk Küvet", DeviceType.ColdPlunge);
        sauna.PairedDeviceId = cold.Id;
        Add("Hidrojen İstasyonu", DeviceType.HydrogenStation);
        Add("Nefes Odası", DeviceType.BreathRoom);
    }

    /// <summary>
    /// Cihazların son bakım tarihi ve o günden beri kullanım süresi. Soğuk küvetin bakımı gelmiş,
    /// Red Light 2'ninki yaklaşmış olsun (kartlarda uyarı görünsün diye).
    /// </summary>
    private static void AddServiceHistory(StudioData data, DateTime now)
    {
        int[] usedHours = { 168, 238, 92, 104, 31, 120 };
        int[] daysAgo = { 41, 63, 27, 34, 12, 55 };
        for (int i = 0; i < data.Devices.Count && i < usedHours.Length; i++)
        {
            data.Devices[i].MinutesSinceService = usedHours[i] * 60;
            data.Devices[i].LastServiceAt = now.Date.AddDays(-daysAgo[i]).AddHours(8);
        }
    }

    /// <summary>
    /// Takvimin boş görünmemesi için randevular.
    ///   Son 6 gün: geçmiş seanslar tamamlanmış randevu olur.
    ///   Bugün ve önümüzdeki 6 gün: planlı randevular (uygulamadaki kurallarla: çakışma yok, hakkı olan danışan).
    ///   Bugünün saati geçmiş randevuları tamamlanır (veya "gelmedi" olur); şu an sürenler cihazda başlamış olur.
    /// Ayrı bir tohumla üretilir; böylece yukarıdaki danışan verisi Aşama 2'dekiyle birebir aynı kalır.
    /// </summary>
    private static void AddAppointments(StudioData data, DateTime now)
    {
        var rng = new Random(Seed + 1);
        var today = DateOnly.FromDateTime(now);
        var therapists = data.Users.Where(u => u.Role == UserRole.Therapist).ToList();

        var recent = data.Clients
            .SelectMany(c => c.History.Select(h => (Client: c, Record: h)))
            .Where(x => DateOnly.FromDateTime(x.Record.Date) >= today.AddDays(-6))
            .OrderBy(x => x.Record.Date)
            .ToList();
        foreach (var (client, record) in recent)
        {
            var a = Place(data, rng, client, record.Service, DateOnly.FromDateTime(record.Date), therapists, record.Date, false);
            if (a is null)
                continue;
            a.Status = AppointmentStatus.Completed;
            a.CompletedAt = a.End;
            record.Date = a.Start;   // geçmiş kaydı randevu saatiyle aynı olsun
        }

        var eligible = data.Clients.Where(c => c.ConsentComplete).ToList();
        for (int d = 0; d <= 6; d++)
        {
            var day = today.AddDays(d);
            int target = rng.Next(16, 23);   // denenecek randevu sayısı; hakkı olmayan veya çakışan eklenmez
            for (int placed = 0, tries = 0; placed < target && tries < 80; tries++)
            {
                var client = eligible[rng.Next(eligible.Count)];
                var services = Enum.GetValues<ServiceType>()
                    .Where(s => AppointmentRules.BlockingWarning(client, s) is null)
                    .ToArray();
                var service = services[rng.Next(services.Length)];

                var a = Place(data, rng, client, service, day, therapists, null, true);
                if (a is null)
                    continue;
                placed++;

                if (d == 0 && a.End <= now)
                {
                    // Bazı seanslarda terapist puan girmemiş: danışan kiosktan puanlayabilir.
                    int? score = rng.NextDouble() < 0.3 ? null : rng.Next(3, 6);
                    if (rng.NextDouble() < 0.1)
                        a.Status = AppointmentStatus.NoShow;
                    else
                    {
                        Arrive(a, a.Start.AddMinutes(-rng.Next(2, 12)), rng);
                        if (AppointmentRules.Complete(data, a, score, now) is not null)
                        {
                            a.Status = AppointmentStatus.NoShow;
                            a.CheckedInAt = null;
                            a.SelfCheckIn = false;
                        }
                    }
                }
                else if (d == 0 && a.Start <= now)
                {
                    // Şu an süren seans: danışan gelmiş, cihazdan birkaç dakika gecikmeyle başlatılmış.
                    Arrive(a, a.Start.AddMinutes(-rng.Next(2, 12)), rng);
                    var started = a.Start.AddMinutes(rng.Next(0, 4));
                    a.StartedAt = started < now ? started : now;
                }
                else if (d == 0 && a.Start <= now.AddMinutes(DeviceRules.EarlyStartMinutes) && rng.NextDouble() < 0.6)
                    Arrive(a, now.AddMinutes(-rng.Next(1, 6)), rng);   // danışan erken geldi, seansı bekliyor
                else if (rng.NextDouble() < 0.06)
                    a.Status = AppointmentStatus.Cancelled;
            }
        }
    }

    /// <summary>Danışan geldi: yarısı kiosktan kendisi giriş yapmış olsun.</summary>
    private static void Arrive(Appointment a, DateTime at, Random rng)
    {
        a.Status = AppointmentStatus.CheckedIn;
        a.CheckedInAt = at;
        a.SelfCheckIn = rng.NextDouble() < 0.5;
    }

    /// <summary>Danışana o gün boş bir cihaz + terapist + saat bulup randevu ekler. Bulamazsa null.</summary>
    private static Appointment? Place(StudioData data, Random rng, Client client, ServiceType service, DateOnly day,
        List<User> therapists, DateTime? preferred, bool checkEntitlement)
    {
        var devices = AppointmentRules.DevicesFor(data, service);
        int minutes = AppointmentRules.DefaultMinutes(data, service);
        int slots = ((AppointmentRules.CloseHour - AppointmentRules.OpenHour) * 60 - minutes) / AppointmentRules.SlotMinutes;
        var opening = day.ToDateTime(new TimeOnly(AppointmentRules.OpenHour, 0));

        for (int attempt = 0; attempt < 12; attempt++)
        {
            var start = attempt == 0 && preferred is not null
                ? preferred.Value
                : opening.AddMinutes(rng.Next(0, slots + 1) * AppointmentRules.SlotMinutes);
            if (start.AddMinutes(minutes) > day.ToDateTime(new TimeOnly(AppointmentRules.CloseHour, 0)))
                continue;

            var a = new Appointment
            {
                ClientId = client.Id,
                TherapistId = therapists[rng.Next(therapists.Count)].Id,
                DeviceId = devices[rng.Next(devices.Count)].Id,
                Service = service,
                Start = start,
                Minutes = minutes,
                CreatedAt = start.AddDays(-rng.Next(1, 8)),
            };
            if (AppointmentRules.Conflicts(data, a).Count > 0)
                continue;
            if (checkEntitlement && !AppointmentRules.CheckEntitlement(data, client, a).IsAllowed)
                return null;

            a.Id = data.NextId();
            data.Appointments.Add(a);
            return a;
        }
        return null;
    }

    private static void AddUser(StudioData data, string fullName, string username, string password, UserRole role)
    {
        data.Users.Add(new User
        {
            Id = data.NextId(),
            FullName = fullName,
            Username = username,
            PasswordHash = Passwords.Hash(password),
            Role = role,
        });
    }

    private static void AddTemplates(StudioData data)
    {
        void Package(string name, ServiceType service, int sessions, decimal price, int days) =>
            data.PackageTemplates.Add(new PackageTemplate
            {
                Id = data.NextId(), Name = name, Service = service, SessionCount = sessions, Price = price, ValidityDays = days
            });

        Package("5 Seans Red Light", ServiceType.RedLight, 5, 1900m, 45);
        Package("10 Seans Red Light", ServiceType.RedLight, 10, 3500m, 90);
        Package("8 Seans Sauna + Soğuk Küvet", ServiceType.SaunaColdPlunge, 8, 4800m, 60);
        Package("10 Seans Hidrojen Su", ServiceType.HydrogenWater, 10, 1500m, 60);
        Package("6 Seans Nefes / HRV", ServiceType.BreathHrv, 6, 2700m, 60);

        data.MembershipTemplates.Add(new MembershipTemplate
        {
            Id = data.NextId(), Name = "Red Light Aylık", MonthlyPrice = 4500m, DailyLimit = 1,
            CoveredServices = { ServiceType.RedLight, ServiceType.SaunaColdPlunge },
        });
        data.MembershipTemplates.Add(new MembershipTemplate
        {
            Id = data.NextId(), Name = "Sınırsız Aylık", MonthlyPrice = 7500m, DailyLimit = 2,
            CoveredServices = { ServiceType.RedLight, ServiceType.SaunaColdPlunge, ServiceType.HydrogenWater, ServiceType.BreathHrv },
        });
    }

    private static Client CreateClient(StudioData data, Random rng, int i, DateTime now, DateOnly today, HashSet<string> usedPhones)
    {
        string first = Names[i, 0];
        string last = Names[i, 1];
        bool missingConsent = MissingConsent.Contains(i);

        string phone;
        do
        {
            phone = $"05{rng.Next(30, 56)}{rng.Next(1000000, 9999999)}";
        }
        while (!usedPhones.Add(phone));

        var client = new Client
        {
            Id = data.NextId(),
            FirstName = first,
            LastName = last,
            Phone = phone,
            Email = $"{Ascii(first)}.{Ascii(last)}@ornekmail.com",
            BirthDate = new DateOnly(rng.Next(1972, 2003), rng.Next(1, 13), rng.Next(1, 28)),
            CreatedAt = missingConsent ? now.AddDays(-rng.Next(1, 5)) : now.AddDays(-rng.Next(95, 400)),
            KvkkApproved = !missingConsent || i != 22,
            RiskFormSigned = !missingConsent,
            ConsentDate = missingConsent ? null : today.AddDays(-rng.Next(95, 400)),
        };

        if (i % 5 == 0)
            client.Notes = "Akşam saatlerini tercih ediyor.";

        void Warning(string text, params ServiceType[] blocked) =>
            client.HealthWarnings.Add(new HealthWarning
            {
                Id = data.NextId(), Description = text, BlockedServices = blocked.ToList(), CreatedAt = client.CreatedAt
            });

        switch (i)
        {
            case 1: Warning("Kalp rahatsızlığı – soğuk küvet yok", ServiceType.SaunaColdPlunge); break;
            case 4: Warning("Işığa duyarlılık (ilaç kullanımı) – red light yok", ServiceType.RedLight); break;
            case 8: Warning("Hamilelik – sauna ve soğuk küvet yok", ServiceType.SaunaColdPlunge); break;
            case 13: Warning("Yüksek tansiyon – seans boyunca yakın takip"); break;
            case 17: Warning("Klostrofobi – nefes odasında kapı aralık bırakılsın"); break;
            case 20: Warning("Epilepsi öyküsü – red light yok", ServiceType.RedLight); break;
        }

        if (i % 2 == 0)
        {
            client.Goals.Add(new Goal
            {
                Id = data.NextId(),
                Text = GoalTexts[i % GoalTexts.Length],
                StartDate = today.AddDays(-rng.Next(10, 80)),
                Status = i % 6 == 0 ? GoalStatus.Achieved : GoalStatus.Active,
            });
        }
        return client;
    }

    /// <summary>
    /// Son 90 günün seansları. Danışan her gün belli bir olasılıkla gelir, tercih ettiği hizmeti alır.
    /// Hakkı yoksa o gün paket satın alınır (ödemesiyle). Hak, gerçek uygulamadaki kuralla düşülür (PackageRules).
    /// </summary>
    private static void AddHistory(StudioData data, Client client, Random rng, int i, DateTime now, DateOnly today)
    {
        var services = Enum.GetValues<ServiceType>()
            .Where(s => !client.HealthWarnings.Any(w => w.BlockedServices.Contains(s)))
            .OrderBy(_ => rng.Next())
            .Take(rng.Next(1, 3))
            .ToArray();
        int weight = rng.Next(1, 6);                 // haftalık yoğunluk: 1 seyrek … 5 çok sık
        double mood = 3.4 + rng.NextDouble() * 1.4;  // his puanı eğilimi

        // Bazı danışanlar aylık üye: üyelik 90 gün önce başlar, her ay yenilenir.
        MembershipTemplate? plan = i switch
        {
            0 or 9 or 15 => data.MembershipTemplates[0],
            6 or 18 => data.MembershipTemplates[1],
            _ => null,
        };
        if (plan is not null)
        {
            for (var start = today.AddDays(-HistoryDays); start <= today; start = start.AddMonths(1))
                SalesRules.SellMembership(data, client, plan, PaymentMethod.Card, start.ToDateTime(new TimeOnly(10, 0)));
        }

        for (int d = HistoryDays; d >= 1; d--)
        {
            var day = today.AddDays(-d);
            if (rng.NextDouble() > weight / 14.0)
                continue;

            var service = services[rng.Next(services.Length)];
            var time = day.ToDateTime(new TimeOnly(rng.Next(9, 21), rng.Next(0, 4) * 15));

            var entitlement = PackageRules.Resolve(client, service, day);
            if (!entitlement.IsAllowed)
            {
                var template = data.PackageTemplates.Where(t => t.Service == service).OrderBy(_ => rng.Next()).First();
                SalesRules.SellPackage(data, client, template, (PaymentMethod)rng.Next(1, 4), time.AddMinutes(-10));
                entitlement = PackageRules.Resolve(client, service, day);
            }
            PackageRules.Consume(entitlement, day);

            int? score = null;
            if (rng.NextDouble() < 0.7)
                score = Math.Clamp((int)Math.Round(mood + (rng.NextDouble() - 0.5) * 1.6), 1, 5);
            client.History.Add(new SessionRecord { Date = time, Service = service, Score = score });
        }
    }

    /// <summary>"Şahin" → "sahin" (e-posta adresi için Türkçe karakterleri sadeleştirir).</summary>
    private static string Ascii(string text)
    {
        var map = new Dictionary<char, char>
        {
            ['ç'] = 'c', ['ğ'] = 'g', ['ı'] = 'i', ['İ'] = 'i', ['ö'] = 'o', ['ş'] = 's', ['ü'] = 'u',
            ['Ç'] = 'c', ['Ğ'] = 'g', ['Ö'] = 'o', ['Ş'] = 's', ['Ü'] = 'u',
        };
        var chars = text.Select(ch => map.TryGetValue(ch, out var plain) ? plain : char.ToLowerInvariant(ch));
        return new string(chars.ToArray());
    }
}
