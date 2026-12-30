using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Yalfan.Api.IntegrationTests.Catalog;
using Yalfan.Api.IntegrationTests.Infrastructure;
using Yalfan.Api.IntegrationTests.Ledger;
using Yalfan.Api.IntegrationTests.Store;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Sales;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Sales;

/// <summary>
/// A customer leaves an order at the store (task 12.2, ADR 0100): at the prices he was shown or not at all, once however often
/// the button is pressed, read by him alone, and never changed after. What the post costs is the migration's here: another
/// class changes it.
/// </summary>
public sealed class StoreOrderTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Orders = "/customer/orders";
    private const string Products = "/panel/catalog/products";
    private const long Post = 2_000_000;

    [Fact]
    public async Task What_is_in_the_cart_becomes_an_order_with_its_prices_its_post_and_its_address()
    {
        var (buyer, _) = await factory.NewCustomerAsync();
        var first = await NewBagAsync(10_000_000);
        var second = await NewBagAsync(15_000_000, "بزرگ", "کوچک");

        var placed = await buyer.PostAsJsonAsync(
            Orders,
            Form(35_000_000, Post, [first.Asked(2), second.Asked(1, size: 1)]) with { PostalCode = "۶۵۱۷۸۵۴۳۲۱", Unit = "3" },
            Cancel);

        Assert.Equal(HttpStatusCode.OK, placed.StatusCode);
        Assert.Equal("no-store", placed.Headers.CacheControl!.ToString());
        Assert.False((await placed.Body()).GetProperty("sentOtherwise").GetBoolean());
        var order = (await placed.Body()).GetProperty("order");
        Assert.True(order.GetProperty("number").GetInt32() >= SalesOrder.FirstNumber);
        Assert.Equal("new", order.GetProperty("status").GetString());
        Assert.Equal((35_000_000, Post, 37_000_000), (Long(order, "bagsTotal"), Long(order, "postCost"), Long(order, "total")));
        Assert.Equal(("سارا احمدی", "همدان", "بلوار ارم", "12"), (Text(order, "buyerName"), Text(order, "city"), Text(order, "address"), Text(order, "houseNumber")));
        Assert.Equal(("3", "6517854321", "post"), (Text(order, "unit"), Text(order, "postalCode"), Text(order, "method")));

        var bags = order.GetProperty("bags").EnumerateArray().ToList();
        Assert.Equal([first.Number, second.Number], bags.Select(bag => bag.GetProperty("number").GetInt32()));
        Assert.Equal([null, "کوچک"], bags.Select(bag => bag.GetProperty("sizeName").GetString()));
        Assert.Equal([20_000_000L, 15_000_000L], bags.Select(bag => Long(bag, "amount")!.Value));
        Assert.All(bags, bag => Assert.NotEqual(JsonValueKind.Null, bag.GetProperty("photo").ValueKind));

        // The same to read again by its number.
        var read = await (await buyer.GetAsync($"{Orders}/{order.GetProperty("number")}", Cancel)).Body();
        Assert.Equal(WithoutTime(order), WithoutTime(read));
    }

    [Fact]
    public async Task The_post_is_free_from_its_purchase_on_and_by_another_way_the_total_is_the_bags()
    {
        var (buyer, _) = await factory.NewCustomerAsync();
        var bag = await NewBagAsync(30_000_000);

        var free = await PlacedAsync(buyer, Form(60_000_000, 0, [bag.Asked(2)]));
        Assert.Equal((0, 60_000_000), (Long(free, "postCost"), Long(free, "total")));

        foreach (var method in new[] { "tipax", "vatan" })
        {
            // Whoever takes it pays for the sending, so what the page said of the post is not asked.
            var order = await PlacedAsync(buyer, Form(30_000_000, Post, [bag.Asked(1)]) with { Method = method });
            Assert.Equal((method, null, 30_000_000), (Text(order, "method"), Long(order, "postCost"), Long(order, "total")));
        }
    }

    [Fact]
    public async Task For_someone_else_and_as_a_gift_it_keeps_the_receiver_and_the_card()
    {
        var (buyer, _) = await factory.NewCustomerAsync();
        var bag = await NewBagAsync(10_000_000);
        var form = Form(10_000_000, Post, [bag.Asked(1)]) with { ReceiverName = "مریم", ReceiverMobile = "۰۹۱۸۱۲۳۴۵۶۷", GiftMessage = "تولدت مبارک\nسارا" };

        var gift = await PlacedAsync(buyer, form with { ForSomeoneElse = true, IsGift = true });
        Assert.Equal(("سارا احمدی", "مریم", "09181234567"), (Text(gift, "buyerName"), Text(gift, "receiverName"), Text(gift, "receiverMobile")));
        Assert.Equal((true, "تولدت مبارک\nسارا"), (gift.GetProperty("isGift").GetBoolean(), Text(gift, "giftMessage")));

        // The boxes not ticked: what stands in the fields under them is not his answer.
        var own = await PlacedAsync(buyer, form with { FormKey = Guid.NewGuid() });
        Assert.Equal((null, null, null), (Text(own, "receiverName"), Text(own, "receiverMobile"), Text(own, "giftMessage")));
    }

    [Fact]
    public async Task An_order_is_his_alone_and_nobody_without_a_session_leaves_one()
    {
        var (buyer, _) = await factory.NewCustomerAsync();
        var (other, _) = await factory.NewCustomerAsync();
        var bag = await NewBagAsync(10_000_000);
        var form = Form(10_000_000, Post, [bag.Asked(1)]);
        var number = (await PlacedAsync(buyer, form)).GetProperty("number").GetInt32();

        foreach (var asked in new[] { number, 999_999 })
        {
            var answer = await other.GetAsync($"{Orders}/{asked}", Cancel);
            Assert.Equal((HttpStatusCode.NotFound, "sales.order_not_found"), (answer.StatusCode, await answer.ErrorCode()));
        }

        // His form's key sent by another is an order of the other's, and tells nothing of this one.
        Assert.NotEqual(number, (await PlacedAsync(other, form)).GetProperty("number").GetInt32());

        using var visitor = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.PostAsJsonAsync(Orders, form, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync($"{Orders}/{number}", Cancel)).StatusCode);
        using var owner = await factory.CreateClientAsAsync(Role.Owner);
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.GetAsync($"{Orders}/{number}", Cancel)).StatusCode);
    }

    [Fact]
    public async Task The_same_form_sent_again_is_the_same_order_even_after_a_price_went_up()
    {
        var (buyer, mobile) = await factory.NewCustomerAsync();
        var bag = await NewBagAsync(10_000_000);
        var form = Form(10_000_000, Post, [bag.Asked(1)]);
        var number = (await PlacedAsync(buyer, form)).GetProperty("number").GetInt32();

        await SetPriceAsync(bag, 12_000_000, shown: 10_000_000);
        var again = await PlacedAsync(buyer, form);

        Assert.Equal((number, 10_000_000), (again.GetProperty("number").GetInt32(), Long(again, "bagsTotal")));
        Assert.Equal(1, await OrdersOfAsync(mobile));
    }

    [Fact]
    public async Task The_same_form_put_right_after_a_lost_answer_is_said_not_to_be_the_order_there_is()
    {
        var (buyer, mobile) = await factory.NewCustomerAsync();
        var bag = await NewBagAsync(10_000_000);
        var form = Form(10_000_000, Post, [bag.Asked(1)]);
        var number = (await PlacedAsync(buyer, form)).GetProperty("number").GetInt32();

        // As it was typed, with another space or a digit of the other keyboard, it is the same.
        foreach (var (sent, otherwise) in new[]
        {
            (form with { BuyerName = " سارا  احمدی ", HouseNumber = "12" }, false),
            (form with { HouseNumber = "14" }, true),
            (form with { Method = "tipax" }, true),
            (form with { IsGift = true }, true),
            (form with { ForSomeoneElse = true, ReceiverName = "مریم", ReceiverMobile = "09181234567" }, true),
            (form with { Bags = [bag.Asked(2)], ShownBags = 20_000_000 }, true),
        })
        {
            var answer = await buyer.PostAsJsonAsync(Orders, sent, Cancel);
            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
            var body = await answer.Body();
            Assert.Equal(otherwise, body.GetProperty("sentOtherwise").GetBoolean());
            var order = body.GetProperty("order");
            Assert.Equal((number, "12", "post", 10_000_000), (order.GetProperty("number").GetInt32(), Text(order, "houseNumber"), Text(order, "method"), Long(order, "bagsTotal")));
        }

        Assert.Equal(1, await OrdersOfAsync(mobile));
    }

    [Fact]
    public async Task A_button_pressed_many_times_at_the_same_moment_leaves_one_order()
    {
        var (buyer, mobile) = await factory.NewCustomerAsync();
        var bag = await NewBagAsync(10_000_000);
        var form = Form(10_000_000, Post, [bag.Asked(1)]);

        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => PlacedAsync(buyer, form)));

        Assert.Single(answers.Select(order => order.GetProperty("number").GetInt32()).Distinct());
        Assert.Equal(1, await OrdersOfAsync(mobile));
    }

    [Fact]
    public async Task The_same_form_saved_at_any_moment_of_another_request_answers_that_order()
    {
        var bag = await NewBagAsync(10_000_000);
        var moment = new CommandMoment();
        await using var watched = moment.Watch(factory);
        var before = 0;
        do
        {
            var (buyer, mobile) = await factory.NewCustomerAsync();
            using var late = watched.CreateClient();
            late.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", buyer.DefaultRequestHeaders.GetValues("Authorization").Single());
            var form = Form(10_000_000, Post, [bag.Asked(1)]);
            var first = 0;
            moment.Before(++before, async () => first = (await PlacedAsync(buyer, form)).GetProperty("number").GetInt32());

            var answer = await PlacedAsync(late, form);

            Assert.Equal(1, await OrdersOfAsync(mobile));
            if (moment.Command is not null)
            {
                Assert.Equal(first, answer.GetProperty("number").GetInt32());
            }
        }
        while (moment.Command is not null);

        // Its own INSERT was among them, where the database is what refuses the second.
        Assert.True(before > 6, $"{before} commands");
    }

    [Fact]
    public async Task A_price_or_a_post_he_was_not_shown_leaves_no_order()
    {
        var (buyer, mobile) = await factory.NewCustomerAsync();
        var bag = await NewBagAsync(12_000_000);

        foreach (var (bags, post) in new[] { (10_000_000L, Post), (12_000_000L, 0L), (12_000_000L, Post + 1) })
        {
            var refused = await buyer.PostAsJsonAsync(Orders, Form(bags, post, [bag.Asked(1)]), Cancel);
            Assert.Equal((HttpStatusCode.Conflict, "sales.prices_changed"), (refused.StatusCode, await refused.ErrorCode()));
        }

        Assert.Equal(0, await OrdersOfAsync(mobile));
    }

    [Fact]
    public async Task A_bag_the_store_does_not_sell_leaves_no_order()
    {
        var (buyer, mobile) = await factory.NewCustomerAsync();
        var bag = await NewBagAsync(10_000_000);
        var sized = await NewBagAsync(10_000_000, "بزرگ");
        var unpriced = await NewBagAsync(null);
        var soldOut = await NewBagAsync(10_000_000);
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        Assert.Equal(HttpStatusCode.OK, (await office.PostAsync($"{Products}/{soldOut.Model}/patterns/{soldOut.Bag}/mark-sold-out", null, Cancel)).StatusCode);
        var hidden = await NewBagAsync(10_000_000);
        Assert.Equal(HttpStatusCode.OK, (await office.PostAsync($"{Products}/{hidden.Model}/hide-from-store", null, Cancel)).StatusCode);

        foreach (var asked in new[]
        {
            bag.Asked(1) with { Key = 9 },
            bag.Asked(1) with { Number = 999_999 },
            bag.Asked(1) with { SizeId = sized.Sizes[0] },
            sized.Asked(1),
            sized.Asked(1) with { SizeId = Guid.NewGuid() },
            unpriced.Asked(1),
            soldOut.Asked(1),
            hidden.Asked(1),
        })
        {
            // With one that is sold beside it: the whole order waits, since he buys what he was shown or nothing.
            var refused = await buyer.PostAsJsonAsync(Orders, Form(20_000_000, Post, [(await NewBagAsync(10_000_000)).Asked(1), asked]), Cancel);
            Assert.Equal((HttpStatusCode.Conflict, "sales.bag_not_sold"), (refused.StatusCode, await refused.ErrorCode()));
        }

        Assert.Equal(0, await OrdersOfAsync(mobile));
    }

    [Fact]
    public async Task Every_wrong_field_is_named_at_once()
    {
        var (buyer, _) = await factory.NewCustomerAsync();
        var bag = await NewBagAsync(10_000_000);

        var refused = await buyer.PostAsJsonAsync(
            Orders,
            Form(10_000_000, Post, [bag.Asked(1)]) with
            {
                BuyerName = " ",
                City = null,
                Address = new string('ا', OrderDelivery.AddressMaxLength + 1),
                HouseNumber = "",
                PostalCode = "123",
                ForSomeoneElse = true,
                ReceiverMobile = "0812",
                IsGift = true,
                Method = "tipax",
            },
            Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        foreach (var (field, code) in new[]
        {
            ("buyerName", "validation.required"),
            ("city", "validation.required"),
            ("address", "validation.too_long"),
            ("houseNumber", "validation.required"),
            ("postalCode", "sales.postal_code_invalid"),
            ("receiverName", "validation.required"),
            ("receiverMobile", "mobile.invalid"),
            ("method", "sales.gift_by_post_only"),
        })
        {
            Assert.Equal(code, await refused.FieldCodeAsync(field));
        }
    }

    [Fact]
    public async Task An_order_of_nothing_or_of_too_much_is_refused()
    {
        var (buyer, _) = await factory.NewCustomerAsync();
        var bag = await NewBagAsync(10_000_000);

        foreach (var bags in new Asked[]?[]
        {
            null,
            [],
            [bag.Asked(0)],
            [bag.Asked(SalesOrder.MaxOfOne + 1)],
            [bag.Asked(1), bag.Asked(2)],
            [.. Enumerable.Range(1, SalesOrder.MaxLines + 1).Select(key => bag.Asked(1) with { Key = key })],
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await buyer.PostAsJsonAsync(Orders, Form(10_000_000, Post, bags), Cancel)).StatusCode);
        }

        var form = Form(10_000_000, Post, [bag.Asked(1)]);
        foreach (var broken in new[] { form with { FormKey = null }, form with { ShownBags = null }, form with { ShownPost = null }, form with { Method = null } })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await buyer.PostAsJsonAsync(Orders, broken, Cancel)).StatusCode);
        }
    }

    [Fact]
    public async Task One_customer_leaves_ten_orders_in_a_day_and_the_same_form_is_answered_after_them_too()
    {
        var (buyer, mobile) = await factory.NewCustomerAsync();
        var bag = await NewBagAsync(10_000_000);
        var forms = Enumerable.Range(0, SalesOrder.MaxPerDay).Select(_ => Form(10_000_000, Post, [bag.Asked(1)])).ToList();
        foreach (var form in forms)
        {
            await PlacedAsync(buyer, form);
        }

        var refused = await buyer.PostAsJsonAsync(Orders, Form(10_000_000, Post, [bag.Asked(1)]), Cancel);
        Assert.Equal((HttpStatusCode.UnprocessableEntity, "sales.too_many_orders"), (refused.StatusCode, await refused.ErrorCode()));
        await PlacedAsync(buyer, forms[0]);
        Assert.Equal(SalesOrder.MaxPerDay, await OrdersOfAsync(mobile));

        factory.Time.Advance(TimeSpan.FromDays(1));
        await PlacedAsync(buyer, Form(10_000_000, Post, [bag.Asked(1)]));
    }

    [Fact]
    public async Task A_new_price_a_new_name_and_a_photo_taken_off_change_no_order()
    {
        var (buyer, _) = await factory.NewCustomerAsync();
        var bag = await NewBagAsync(10_000_000);
        var order = await PlacedAsync(buyer, Form(10_000_000, Post, [bag.Asked(1)]));
        var name = Text(order.GetProperty("bags")[0], "name");

        await SetPriceAsync(bag, 99_000_000, shown: 10_000_000);
        await using (var connection = new NpgsqlConnection(factory.ConnectionString))
        {
            await connection.OpenAsync(Cancel);
            await using var rename = new NpgsqlCommand("UPDATE product_translations SET name = name || ' نو' WHERE product_id = @id", connection);
            rename.Parameters.AddWithValue("id", bag.Model);
            Assert.Equal(1, await rename.ExecuteNonQueryAsync(Cancel));
        }

        using var office = await factory.CreateClientAsAsync(Role.Operator);
        await office.PostAsync($"{Products}/{bag.Model}/hide-from-store", null, Cancel);

        var read = await (await buyer.GetAsync($"{Orders}/{order.GetProperty("number")}", Cancel)).Body();
        Assert.Equal((12_000_000, name), (Long(read, "total"), Text(read.GetProperty("bags")[0], "name")));
    }

    [Fact]
    public async Task The_audit_says_which_customer_left_it_and_nothing_of_who_he_is_or_where_he_lives()
    {
        var (buyer, mobile) = await factory.NewCustomerAsync();
        var bag = await NewBagAsync(10_000_000);
        var number = (await PlacedAsync(buyer, Form(10_000_000, Post, [bag.Asked(1)]) with
        {
            BuyerName = "نام‌خریدار",
            City = "شهرخریدار",
            Address = "نشانی‌خریدار",
            HouseNumber = "پلاک‌خریدار",
            Unit = "واحدخریدار",
            PostalCode = "6517854321",
            ForSomeoneElse = true,
            ReceiverName = "نام‌گیرنده",
            ReceiverMobile = "09187654321",
            IsGift = true,
            GiftMessage = "متن‌کارت",
        })).GetProperty("number").GetInt32();

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var order = await db.SalesOrders.AsNoTracking().Include(each => each.Lines).SingleAsync(each => each.Number == number, Cancel);
        var ids = order.Lines.Select(line => line.Id.ToString()).Append(order.Id.ToString()).ToList();
        var entries = await db.AuditEntries.AsNoTracking().Where(entry => ids.Contains(entry.EntityId)).ToListAsync(Cancel);

        Assert.Equal(["sales_order_lines", "sales_orders"], entries.Select(entry => entry.EntityType).Order());
        Assert.All(entries, entry =>
        {
            Assert.Equal((AuditActor.Customer, (Guid?)order.CustomerId, (Guid?)null), (entry.Actor, entry.CustomerId, entry.UserId));
            Assert.Equal(AuditAction.Created, entry.Action);
            foreach (var his in new[] { "خریدار", "گیرنده", "کارت", "6517854321", "09187654321", mobile })
            {
                Assert.DoesNotContain(his, JsonSerializer.Deserialize<JsonElement>(entry.Changes).ToString(), StringComparison.Ordinal);
                Assert.DoesNotContain(his, Unescaped(entry.Changes), StringComparison.Ordinal);
            }
        });
    }

    [Theory]
    [InlineData("UPDATE sales_order_lines SET unit_price = 1")]
    [InlineData("UPDATE sales_order_lines SET count = 9")]
    [InlineData("DELETE FROM sales_order_lines")]
    [InlineData("TRUNCATE sales_order_lines")]
    [InlineData("UPDATE sales_orders SET post_cost = 0")]
    [InlineData("UPDATE sales_orders SET number = number + 1000")]
    [InlineData("UPDATE sales_orders SET placed_at = now()")]
    [InlineData("UPDATE sales_orders SET method = 'Tipax', post_cost = NULL, post_cost_currency = NULL")]
    [InlineData("DELETE FROM sales_orders")]
    [InlineData("TRUNCATE sales_orders CASCADE")]
    public async Task The_database_refuses_to_change_or_delete_what_was_left(string sql)
    {
        var (buyer, _) = await factory.NewCustomerAsync();
        await PlacedAsync(buyer, Form(10_000_000, Post, [(await NewBagAsync(10_000_000)).Asked(1)]));

        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        var refused = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(Cancel));
        Assert.Equal("P0001", refused.SqlState);
    }

    /// <summary>The order as answered, but for the moment, which the database keeps to the microsecond.</summary>
    private static string WithoutTime(JsonElement order) =>
        string.Join('\n', order.EnumerateObject().Where(property => property.Name != "placedAt").Select(property => property.ToString()));

    private static string Unescaped(string json)
    {
        using var document = JsonDocument.Parse(json);
        return string.Join('\n', Strings(document.RootElement));

        static IEnumerable<string> Strings(JsonElement element) => element.ValueKind switch
        {
            JsonValueKind.Object => element.EnumerateObject().SelectMany(property => Strings(property.Value)),
            JsonValueKind.Array => element.EnumerateArray().SelectMany(Strings),
            JsonValueKind.String => [element.GetString()!],
            _ => [],
        };
    }

    private static long? Long(JsonElement of, string name) =>
        of.GetProperty(name) is { ValueKind: not JsonValueKind.Null } value ? value.GetInt64() : null;

    private static string? Text(JsonElement of, string name) => of.GetProperty(name).GetString();

    private static OrderForm Form(long shownBags, long shownPost, Asked[]? bags) => new(
        Guid.NewGuid(), bags, shownBags, shownPost, "سارا احمدی", false, null, null, "همدان", "بلوار ارم", "12", null, null, "post", false, null);

    private static async Task<JsonElement> PlacedAsync(HttpClient buyer, OrderForm form)
    {
        var response = await buyer.PostAsJsonAsync(Orders, form, Cancel);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Cancel));
        return (await response.Body()).GetProperty("order");
    }

    private async Task<int> OrdersOfAsync(string mobile)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(
            "SELECT count(*)::int FROM sales_orders o JOIN customers c ON c.id = o.customer_id WHERE c.mobile_number = @mobile", connection);
        command.Parameters.AddWithValue("mobile", mobile);
        return (int)(await command.ExecuteScalarAsync(Cancel))!;
    }

    private async Task SetPriceAsync(ShopBag bag, long? amount, long? shown)
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var saved = await office.PutAsJsonAsync($"{Products}/{bag.Model}/price", new { amount, shown }, Cancel);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
    }

    /// <summary>A model of one bag, shown in the store at this price.</summary>
    private async Task<ShopBag> NewBagAsync(long? price, params string[] sizes)
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف"), sizes });
        var (bag, _) = await office.NewBagAsync(id);
        Assert.Equal(HttpStatusCode.OK, (await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel)).StatusCode);
        var made = new ShopBag(id, bag, number, []);
        if (price is not null)
        {
            await SetPriceAsync(made, price, shown: null);
        }

        var shown = await (await office.GetAsync($"/store/fa/bags/{number}", Cancel)).Body();
        return made with { Sizes = shown.GetProperty("sizes").EnumerateArray().Select(size => size.GetProperty("id").GetGuid()).ToList() };
    }

    private sealed record ShopBag(Guid Model, Guid Bag, int Number, List<Guid> Sizes)
    {
        public Asked Asked(int count, int? size = null) => new(Number, 1, size is { } index ? Sizes[index] : null, count);
    }

    private sealed record Asked(int Number, int Key, Guid? SizeId, int Count);

    private sealed record OrderForm(
        Guid? FormKey,
        Asked[]? Bags,
        long? ShownBags,
        long? ShownPost,
        string? BuyerName,
        bool ForSomeoneElse,
        string? ReceiverName,
        string? ReceiverMobile,
        string? City,
        string? Address,
        string? HouseNumber,
        string? Unit,
        string? PostalCode,
        string? Method,
        bool IsGift,
        string? GiftMessage);
}
