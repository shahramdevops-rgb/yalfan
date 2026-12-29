using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StoreNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "store_notes",
                columns: table => new
                {
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    locale = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_store_notes", x => new { x.kind, x.locale });
                });

            // The workshop's first texts, in the developer's words (1405/10/08) with the washing filled out, and their
            // Arabic and English (ADR 0095). Inserted here rather than with HasData, as the stages are, so what the
            // workshop writes over them is never compared against seed data. Written by the migration, so they have no
            // audit entry; the workshop's first change is the first.
            migrationBuilder.InsertData(
                table: "store_notes",
                columns: ["kind", "locale", "text"],
                values: new object[,]
                {
                    {
                        "Care", "fa",
                        "کیف را می‌توانید در ماشین لباسشویی بشویید.\n" +
                        "پیش از شستن، آن را خالی کنید و زیپ‌هایش را ببندید.\n" +
                        "با آب سرد، دور ملایم و شویندهٔ بدون سفیدکننده بشویید و بار اول آن را از لباس‌های روشن جدا کنید.\n" +
                        "در سایه و هوای آزاد خشک کنید، نه در خشک‌کن."
                    },
                    {
                        "Care", "ar",
                        "يمكن غسل الحقيبة في الغسالة.\n" +
                        "أفرغها وأغلق سحّاباتها قبل الغسل.\n" +
                        "اغسلها بماء بارد ودورة هادئة ومنظّف بلا مبيّض، وافصلها في المرة الأولى عن الملابس الفاتحة.\n" +
                        "جفّفها في الظل والهواء الطلق، لا في المجفّف."
                    },
                    {
                        "Care", "en",
                        "The bag can go in the washing machine.\n" +
                        "Empty it and close its zips first.\n" +
                        "Use cold water, a gentle cycle and a detergent without bleach, and keep it apart from light clothes the first time.\n" +
                        "Dry it in the shade and open air, not in a tumble dryer."
                    },
                    {
                        "Delivery", "fa",
                        "کیف تا سه روز کاری پس از خرید بسته‌بندی و به پست، تیپاکس یا باربری وطن سپرده می‌شود.\n" +
                        "هزینهٔ پست ۲٬۰۰۰٬۰۰۰ ریال است و هنگام خرید پرداخت می‌شود؛ برای خرید ۶۰٬۰۰۰٬۰۰۰ ریال و بیشتر، پست رایگان است.\n" +
                        "هزینهٔ تیپاکس و باربری وطن پس‌کرایه است: هنگام تحویل گرفتن می‌پردازید.\n" +
                        "اینکه از آن پس چند روزه به دستتان برسد، به روش ارسال و شهر شما بستگی دارد."
                    },
                    {
                        "Delivery", "ar",
                        "تُغلَّف الحقيبة وتُسلَّم إلى البريد الإيراني أو تيباكس أو شركة وطن للشحن خلال ثلاثة أيام عمل من الشراء.\n" +
                        "مع تيباكس وشركة وطن تدفع أجرة الشحن عند الاستلام، ومع البريد الإيراني تدفعها عند الشراء.\n" +
                        "أما مدة وصولها بعد ذلك فتعتمد على طريقة الشحن ومدينتك.\n" +
                        "للشحن إلى خارج إيران، تواصل مع الورشة."
                    },
                    {
                        "Delivery", "en",
                        "Your bag is packed and handed to Iran Post, Tipax or Vatan freight within three working days of buying it.\n" +
                        "With Tipax and Vatan freight, you pay for shipping when the bag reaches you; with Iran Post, when you buy it.\n" +
                        "How long it takes from there depends on the carrier and your city.\n" +
                        "For shipping outside Iran, contact the workshop."
                    },
                    {
                        "Returns", "fa",
                        "اگر از کیف راضی نبودید، یا پارگی، زدگی یا ایراد دیگری داشت، پسش می‌گیریم.\n" +
                        "تا هفت روز کاری پس از رسیدن کیف، با کارگاه تماس بگیرید و کد آن را بگویید."
                    },
                    {
                        "Returns", "ar",
                        "إذا لم ترضك الحقيبة، أو كان فيها تمزّق أو أي عيب آخر، نستردّها منك.\n" +
                        "تواصل مع الورشة خلال سبعة أيام عمل من وصولها واذكر رمزها."
                    },
                    {
                        "Returns", "en",
                        "If you are not happy with your bag, or it has a tear or any other flaw, we take it back.\n" +
                        "Contact the workshop within seven working days of receiving it, and give the bag's code."
                    },
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "store_notes");
        }
    }
}
