// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using System.Text.Json;
using System.Threading.Tasks;
using Content.Server.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NUnit.Framework;

namespace Content.Tests.DeadSpace.TTS;

[TestFixture]
public sealed class TtsVoicesMigrationTest
{
    [Test]
    public async Task UpgradingLegacyDatabasePreservesCharacter()
    {
        var options = new DbContextOptionsBuilder<SqliteServerDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        await using var db = new SqliteServerDbContext(options);
        await db.Database.OpenConnectionAsync();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20260909145529_LowPlayerPreset");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO preference
                (preference_id, user_id, selected_character_slot, admin_ooc_color, construction_favorites, favorite_antags)
            VALUES (1, '00000000-0000-0000-0000-000000000001', 0, '#FFFFFF', '[]', '[]');

            INSERT INTO profile
                (profile_id, preference_id, slot, char_name, flavor_text, age, sex, gender, species, voice, spawn_priority,
                 pref_unavailable, hair_name, facial_hair_name, hair_color, facial_hair_color, eye_color, skin_color,
                 hair_gradient_color, hair_gradient_enabled)
            VALUES (1, 1, 0, 'Старый персонаж', 'Описание', 25, 'Male', 'Male', 'Human', 'Eugene', 0, 0,
                    'Bald', 'Shaved', '#000000', '#000000', '#000000', '#000000', '#000000', 0);
            """);

        // The current EF model requires the latest schema, including migrations after TtsVoices.
        await migrator.MigrateAsync();
        var profile = await db.Profile.SingleAsync();
        Assert.Multiple(() =>
        {
            Assert.That(profile.CharacterName, Is.EqualTo("Старый персонаж"));
            Assert.That(profile.FlavorText, Is.EqualTo("Описание"));
            Assert.That(profile.Voice, Is.EqualTo("Eugene"));
            Assert.That(profile.TtsVoices!.RootElement.GetProperty("silero").GetString(), Is.EqualTo("Eugene"));
            Assert.That(profile.Age, Is.EqualTo(25));
        });

        using var voices = JsonDocument.Parse("{\"silero\":\"Eugene\",\"ntts\":\"NTTSKleiner\"}");
        profile.TtsVoices = voices;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        profile = await db.Profile.SingleAsync();
        Assert.Multiple(() =>
        {
            Assert.That(profile.TtsVoices!.RootElement.GetProperty("silero").GetString(), Is.EqualTo("Eugene"));
            Assert.That(profile.TtsVoices!.RootElement.GetProperty("ntts").GetString(), Is.EqualTo("NTTSKleiner"));
        });

        profile.TtsVoices = null;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        profile = await db.Profile.SingleAsync();
        Assert.Multiple(() =>
        {
            Assert.That(profile.TtsVoices, Is.Null);
            Assert.That(profile.Voice, Is.EqualTo("Eugene"));
        });
    }
}
