using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Web_projesi.Models
{
    public class VeterinerModelleri
    {
        public enum RandevuDurumu
        {
            Bekliyor = 0,
            Onaylandi = 1,
            Reddedildi = 2,
            Tamamlandi = 3
        }

        public class Klinik
        {
            public int Id { get; set; }

            [Required, StringLength(120)]
            public string Ad { get; set; } = string.Empty;

            [StringLength(250)]
            public string? Adres { get; set; }

            public TimeSpan AcilisSaati { get; set; } = new(9, 0, 0);
            public TimeSpan KapanisSaati { get; set; } = new(19, 0, 0);

            public ICollection<Hizmet> Hizmetler { get; set; } = new List<Hizmet>();
            public ICollection<Veteriner> Veterinerler { get; set; } = new List<Veteriner>();
        }

        public class Hizmet
        {
            public int Id { get; set; }

            [Required, StringLength(100)]
            public string Ad { get; set; } = string.Empty;

            [Range(5, 480)]
            public int SureDakika { get; set; } = 30;

            [Column(TypeName = "decimal(10,2)")]
            [Range(0, 100000)]
            public decimal Ucret { get; set; }

            public int KlinikId { get; set; }
            public Klinik? Klinik { get; set; }

            public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>();
        }

        public class Veteriner
        {
            public int Id { get; set; }

            [Required, StringLength(120)]
            public string AdSoyad { get; set; } = string.Empty;

            [Required, StringLength(100)]
            public string UzmanlikAlani { get; set; } = string.Empty;

            public TimeSpan MesaiBaslangic { get; set; } = new(9, 0, 0);
            public TimeSpan MesaiBitis { get; set; } = new(18, 0, 0);

            public int KlinikId { get; set; }
            public Klinik? Klinik { get; set; }

            public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>();
        }

        public class EvcilHayvan
        {
            public int Id { get; set; }

            [Required, StringLength(80)]
            public string Ad { get; set; } = string.Empty;

            [Required, StringLength(50)]
            public string Tur { get; set; } = string.Empty; // Kedi, Köpek vb.

            [StringLength(60)]
            public string? Irk { get; set; }

            public DateTime DogumTarihi { get; set; }

            [Range(0.1, 300)]
            public double Kilo { get; set; }

            public string? FotografYolu { get; set; }

            // Identity kullanıcısı ile ilişki (Hayvan sahibi)
            [Required]
            public string SahipId { get; set; } = string.Empty;

            public ICollection<AsiKaydi> AsiKayitlari { get; set; } = new List<AsiKaydi>();
            public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>();
        }

        public class AsiKaydi
        {
            public int Id { get; set; }

            [Required, StringLength(100)]
            public string AsiAdi { get; set; } = string.Empty;

            public DateTime YapildigiTarih { get; set; }
            public DateTime? SonrakiDozTarihi { get; set; }

            public int EvcilHayvanId { get; set; }
            public EvcilHayvan? EvcilHayvan { get; set; }
        }

        public class Randevu
        {
            public int Id { get; set; }

            public DateTime BaslangicZamani { get; set; }
            public RandevuDurumu Durum { get; set; } = RandevuDurumu.Bekliyor;

            [StringLength(500)]
            public string? MuayeneNotu { get; set; }

            public int EvcilHayvanId { get; set; }
            public EvcilHayvan? EvcilHayvan { get; set; }

            public int HizmetId { get; set; }
            public Hizmet? Hizmet { get; set; }

            public int VeterinerId { get; set; }
            public Veteriner? Veteriner { get; set; }
        }
    }
}
