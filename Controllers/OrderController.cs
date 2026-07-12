using Exam_MT7.Data;
using Exam_MT7.Models;
using Exam_MT7.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using System.Text.Json;

namespace Exam_MT7.Controllers
{
    [Authorize]
    public class OrderController : BaseController
    {
        public OrderController(ApplicationDbContext context) : base(context)
        {
        }

        // GET: Order
        public async Task<IActionResult> Index()
        {
            var orders = await _context.Orders
                .Include(o => o.Customer)
                .OrderByDescending(o => o.OrderDate)
                .Select(o => new OrderMasterViewModel
                {
                    OrderId = o.OrderId,
                    CustomerName = o.Customer!.CustomerName,
                    ContactNumber = o.Customer.ContactNumber,
                    ContactAddress = o.Customer.ContactAddress,
                    OrderDate = o.OrderDate,
                    TotalAmount = o.TotalAmount,
                    CustomerId = o.CustomerId
                })
                .ToListAsync();

            return View(orders);
        }

        // GET: Order/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return BadRequest();

            var order = await _context.Orders
                .Include(o => o.Customer)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.ProductCategory)
                .FirstOrDefaultAsync(o => o.OrderId == id);

            if (order == null) return NotFound();

            var model = new OrderMasterViewModel
            {
                OrderId = order.OrderId,
                CustomerName = order.Customer!.CustomerName,
                ContactNumber = order.Customer.ContactNumber,
                ContactAddress = order.Customer.ContactAddress,
                OrderDate = order.OrderDate,
                TotalAmount = order.TotalAmount,
                OrderDetailsList = order.OrderDetails.Select(od => new OrderDetailsViewModel
                {
                    ProductName = od.Product?.ProductName,
                    CategoryName = od.ProductCategory?.CategoryName,
                    OrderQuantity = od.OrderQuantity,
                    OrderUnit = od.OrderUnit,
                    UnitPrice = od.UnitPrice,
                    Amount = od.Amount
                }).ToList()
            };

            return View(model);
        }

        // GET: Order/Create
        public async Task<IActionResult> Create()
        {
            ViewBag.ProductCategories = new SelectList(await _context.ProductCategories.ToListAsync(), "ProductCategoryId", "CategoryName");
            return View(new OrderMasterViewModel());
        }

        // POST: Order/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(OrderMasterViewModel model, string? OrderDetailsListJson)
        {
            // Deserialize JSON order details
            if (!string.IsNullOrEmpty(OrderDetailsListJson))
            {
                model.OrderDetailsList = JsonSerializer.Deserialize<List<OrderDetailsViewModel>>(OrderDetailsListJson)
                    ?? new List<OrderDetailsViewModel>();
            }

            if (ModelState.IsValid)
            {
                if (model.OrderDetailsList == null || !model.OrderDetailsList.Any())
                {
                    TempData["ErrorMessage"] = "Please add at least one product to the order.";
                    ViewBag.ProductCategories = new SelectList(await _context.ProductCategories.ToListAsync(), "ProductCategoryId", "CategoryName");
                    return View(model);
                }

                using (var transaction = await _context.Database.BeginTransactionAsync())
                {
                    try
                    {
                        // Validate stock availability
                        foreach (var item in model.OrderDetailsList)
                        {
                            var product = await _context.Products.FindAsync(item.ProductId);
                            if (product == null || product.AvailableQuantity < item.OrderQuantity)
                            {
                                TempData["ErrorMessage"] = $"Insufficient stock for {product?.ProductName}. Available: {product?.AvailableQuantity ?? 0}";
                                ViewBag.ProductCategories = new SelectList(await _context.ProductCategories.ToListAsync(), "ProductCategoryId", "CategoryName");
                                return View(model);
                            }
                        }

                        // Create or find customer
                        var customer = await _context.Customers
                            .FirstOrDefaultAsync(c => c.ContactNumber == model.ContactNumber);

                        if (customer == null)
                        {
                            customer = new Customer
                            {
                                CustomerName = model.CustomerName,
                                ContactNumber = model.ContactNumber,
                                ContactAddress = model.ContactAddress
                            };
                            _context.Customers.Add(customer);
                            await _context.SaveChangesAsync();
                        }

                        // Create order
                        var order = new Order
                        {
                            CustomerId = customer.CustomerId,
                            OrderDate = DateTime.Now,
                            TotalAmount = model.OrderDetailsList.Sum(d => d.Amount)
                        };
                        _context.Orders.Add(order);
                        await _context.SaveChangesAsync();

                        // Create order details and update product quantity
                        foreach (var item in model.OrderDetailsList)
                        {
                            var orderDetail = new OrderDetail
                            {
                                OrderId = order.OrderId,
                                ProductCategoryId = item.ProductCategoryId,
                                ProductId = item.ProductId,
                                OrderQuantity = item.OrderQuantity,
                                OrderUnit = item.OrderUnit,
                                UnitPrice = item.UnitPrice,
                                Amount = item.Amount
                            };
                            _context.OrderDetails.Add(orderDetail);

                            var product = await _context.Products.FindAsync(item.ProductId);
                            if (product != null)
                            {
                                product.AvailableQuantity -= item.OrderQuantity;
                                _context.Entry(product).State = EntityState.Modified;
                            }
                        }

                        await _context.SaveChangesAsync();
                        await transaction.CommitAsync();

                        TempData["SuccessMessage"] = "Order placed successfully!";
                        return RedirectToAction(nameof(Index));
                    }
                    catch (Exception ex)
                    {
                        await transaction.RollbackAsync();
                        TempData["ErrorMessage"] = "Error placing order: " + ex.Message;
                        ViewBag.ProductCategories = new SelectList(await _context.ProductCategories.ToListAsync(), "ProductCategoryId", "CategoryName");
                        return View(model);
                    }
                }
            }

            ViewBag.ProductCategories = new SelectList(await _context.ProductCategories.ToListAsync(), "ProductCategoryId", "CategoryName");
            return View(model);
        }

        // GET: Order/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return BadRequest();

            var order = await _context.Orders
                .Include(o => o.Customer)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                        .ThenInclude(p => p.ProductCategory)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.ProductCategory)
                .FirstOrDefaultAsync(o => o.OrderId == id);

            if (order == null) return NotFound();

            var model = new OrderMasterViewModel
            {
                OrderId = order.OrderId,
                CustomerName = order.Customer!.CustomerName,
                ContactNumber = order.Customer.ContactNumber,
                ContactAddress = order.Customer.ContactAddress,
                CustomerId = order.CustomerId,
                OrderDate = order.OrderDate,
                TotalAmount = order.TotalAmount,
                OrderDetailsList = order.OrderDetails.Select(od => new OrderDetailsViewModel
                {
                    OrderDetailId = od.OrderDetailId,
                    ProductCategoryId = od.ProductCategoryId,
                    CategoryName = od.ProductCategory?.CategoryName,
                    ProductId = od.ProductId,
                    ProductName = od.Product?.ProductName,
                    OrderQuantity = od.OrderQuantity,
                    OrderUnit = od.OrderUnit ?? string.Empty,
                    UnitPrice = od.UnitPrice,
                    Amount = od.Amount,
                    AvailableQuantity = (od.Product?.AvailableQuantity ?? 0) + od.OrderQuantity
                }).ToList()
            };

            ViewBag.ProductCategories = new SelectList(await _context.ProductCategories.ToListAsync(), "ProductCategoryId", "CategoryName");
            return View(model);
        }

        // POST: Order/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(OrderMasterViewModel model, string? OrderDetailsListJson)
        {
            // Deserialize JSON order details
            if (!string.IsNullOrEmpty(OrderDetailsListJson))
            {
                model.OrderDetailsList = JsonSerializer.Deserialize<List<OrderDetailsViewModel>>(OrderDetailsListJson)
                    ?? new List<OrderDetailsViewModel>();
            }

            if (ModelState.IsValid)
            {
                if (model.OrderDetailsList == null || !model.OrderDetailsList.Any())
                {
                    TempData["ErrorMessage"] = "Please add at least one product to the order.";
                    ViewBag.ProductCategories = new SelectList(await _context.ProductCategories.ToListAsync(), "ProductCategoryId", "CategoryName");
                    return View(model);
                }

                using (var transaction = await _context.Database.BeginTransactionAsync())
                {
                    try
                    {
                        var order = await _context.Orders
                            .Include(o => o.OrderDetails)
                            .FirstOrDefaultAsync(o => o.OrderId == model.OrderId);

                        if (order == null) return NotFound();

                        // Restore product quantities from old order details
                        foreach (var oldDetail in order.OrderDetails)
                        {
                            var product = await _context.Products.FindAsync(oldDetail.ProductId);
                            if (product != null) product.AvailableQuantity += oldDetail.OrderQuantity;
                        }

                        // Validate new stock availability
                        foreach (var item in model.OrderDetailsList)
                        {
                            var product = await _context.Products.FindAsync(item.ProductId);
                            if (product == null || product.AvailableQuantity < item.OrderQuantity)
                            {
                                await transaction.RollbackAsync();
                                TempData["ErrorMessage"] = $"Insufficient stock for {product?.ProductName}. Available: {product?.AvailableQuantity ?? 0}";
                                ViewBag.ProductCategories = new SelectList(await _context.ProductCategories.ToListAsync(), "ProductCategoryId", "CategoryName");
                                return View(model);
                            }
                        }

                        // CUSTOMER MANAGEMENT LOGIC - 4 SCENARIOS
                        var currentCustomer = await _context.Customers.FindAsync(model.CustomerId);

                        if (currentCustomer != null)
                        {
                            bool phoneChanged = currentCustomer.ContactNumber != model.ContactNumber;
                            bool nameChanged = currentCustomer.CustomerName != model.CustomerName;
                            bool addressChanged = currentCustomer.ContactAddress != model.ContactAddress;

                            if (phoneChanged && nameChanged)
                            {
                                // BOTH NAME AND PHONE CHANGED -> update current customer
                                currentCustomer.CustomerName = model.CustomerName;
                                currentCustomer.ContactNumber = model.ContactNumber;
                                currentCustomer.ContactAddress = model.ContactAddress;
                                _context.Entry(currentCustomer).State = EntityState.Modified;

                                TempData["InfoMessage"] = "Customer information updated (name and phone changed).";
                            }
                            else if (phoneChanged && !nameChanged)
                            {
                                // PHONE CHANGED, NAME SAME
                                var existingCustomerWithNewPhone = await _context.Customers
                                    .FirstOrDefaultAsync(c => c.ContactNumber == model.ContactNumber);

                                if (existingCustomerWithNewPhone != null)
                                {
                                    // New phone belongs to existing customer -> switch order customer
                                    order.CustomerId = existingCustomerWithNewPhone.CustomerId;
                                    TempData["InfoMessage"] = $"Phone changed. Order linked to existing customer: {existingCustomerWithNewPhone.CustomerName}";
                                }
                                else
                                {
                                    // New phone doesn't exist -> create new customer and link
                                    var newCustomer = new Customer
                                    {
                                        CustomerName = model.CustomerName,
                                        ContactNumber = model.ContactNumber,
                                        ContactAddress = model.ContactAddress
                                    };

                                    _context.Customers.Add(newCustomer);
                                    await _context.SaveChangesAsync();

                                    order.CustomerId = newCustomer.CustomerId;
                                    TempData["InfoMessage"] = $"New phone number detected. Created new customer: {newCustomer.CustomerName}";
                                }
                            }
                            else if (!phoneChanged && (nameChanged || addressChanged))
                            {
                                // ONLY NAME/ADDRESS CHANGED -> don't update customer (protect other orders)
                                TempData["InfoMessage"] = "Only name/address changed. Customer record preserved for other orders.";
                            }
                            else
                            {
                                // NO CHANGES or ONLY ADDRESS CHANGED
                                if (addressChanged)
                                {
                                    currentCustomer.ContactAddress = model.ContactAddress;
                                    _context.Entry(currentCustomer).State = EntityState.Modified;
                                }
                            }
                        }

                        // Remove old order details
                        _context.OrderDetails.RemoveRange(order.OrderDetails);

                        // Update order
                        order.OrderDate = model.OrderDate;
                        order.TotalAmount = model.OrderDetailsList.Sum(d => d.Amount);

                        // Add new order details and update product quantities
                        foreach (var item in model.OrderDetailsList)
                        {
                            var orderDetail = new OrderDetail
                            {
                                OrderId = order.OrderId,
                                ProductCategoryId = item.ProductCategoryId,
                                ProductId = item.ProductId,
                                OrderQuantity = item.OrderQuantity,
                                OrderUnit = item.OrderUnit,
                                UnitPrice = item.UnitPrice,
                                Amount = item.Amount
                            };
                            _context.OrderDetails.Add(orderDetail);

                            var product = await _context.Products.FindAsync(item.ProductId);
                            if (product != null)
                            {
                                product.AvailableQuantity -= item.OrderQuantity;
                                _context.Entry(product).State = EntityState.Modified;
                            }
                        }

                        await _context.SaveChangesAsync();
                        await transaction.CommitAsync();

                        TempData["SuccessMessage"] = "Order updated successfully!";
                        return RedirectToAction(nameof(Index));
                    }
                    catch (Exception ex)
                    {
                        await transaction.RollbackAsync();
                        TempData["ErrorMessage"] = "Error updating order: " + ex.Message;
                        ViewBag.ProductCategories = new SelectList(await _context.ProductCategories.ToListAsync(), "ProductCategoryId", "CategoryName");
                        return View(model);
                    }
                }
            }

            ViewBag.ProductCategories = new SelectList(await _context.ProductCategories.ToListAsync(), "ProductCategoryId", "CategoryName");
            return View(model);
        }

        // GET: Order/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return BadRequest();

            var order = await _context.Orders
                .Include(o => o.Customer)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.ProductCategory)
                .FirstOrDefaultAsync(o => o.OrderId == id);

            if (order == null) return NotFound();

            var model = new OrderMasterViewModel
            {
                OrderId = order.OrderId,
                CustomerName = order.Customer!.CustomerName,
                ContactNumber = order.Customer.ContactNumber,
                ContactAddress = order.Customer.ContactAddress,
                OrderDate = order.OrderDate,
                TotalAmount = order.TotalAmount,
                OrderDetailsList = order.OrderDetails.Select(od => new OrderDetailsViewModel
                {
                    ProductName = od.Product?.ProductName,
                    CategoryName = od.ProductCategory?.CategoryName,
                    OrderQuantity = od.OrderQuantity,
                    OrderUnit = od.OrderUnit,
                    UnitPrice = od.UnitPrice,
                    Amount = od.Amount
                }).ToList()
            };

            return View(model);
        }

        // POST: Order/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    var order = await _context.Orders
                        .Include(o => o.OrderDetails)
                        .FirstOrDefaultAsync(o => o.OrderId == id);

                    if (order == null) return NotFound();

                    // Restore product quantities
                    foreach (var detail in order.OrderDetails)
                    {
                        var product = await _context.Products.FindAsync(detail.ProductId);
                        if (product != null)
                        {
                            product.AvailableQuantity += detail.OrderQuantity;
                            _context.Entry(product).State = EntityState.Modified;
                        }
                    }

                    // Remove order details
                    _context.OrderDetails.RemoveRange(order.OrderDetails);

                    // Remove order
                    _context.Orders.Remove(order);

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    TempData["SuccessMessage"] = "Order deleted successfully!";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    TempData["ErrorMessage"] = "Error deleting order: " + ex.Message;
                    return RedirectToAction(nameof(Index));
                }
            }
        }

        // AJAX: Get Product Details
        [HttpGet]
        public async Task<JsonResult> GetProductDetails(int productId)
        {
            var product = await _context.Products.FindAsync(productId);
            if (product == null)
            {
                return Json(new { success = false, message = "Product not available" });
            }

            return Json(new
            {
                success = true,
                unit = product.Unit,
                unitPrice = product.UnitPrice,
                availableQuantity = product.AvailableQuantity
            });
        }

        // AJAX: Get Products by Category
        [HttpGet]
        public async Task<JsonResult> GetProductsByCategory(int categoryId)
        {
            var products = await _context.Products
                .Where(p => p.ProductCategoryId == categoryId && p.IsActive)
                .Select(p => new
                {
                    ProductId = p.ProductId,
                    ProductName = p.ProductName,
                    Unit = p.Unit,
                    UnitPrice = p.UnitPrice,
                    AvailableQuantity = p.AvailableQuantity
                })
                .OrderBy(p => p.ProductName)
                .ToListAsync();

            return Json(products);
        }

        
        // GET: Order/CustomerSummary
        public async Task<IActionResult> CustomerSummary()
        {
            // Build the summary list the view expects
            var model = await _context.Customers
                .OrderBy(c => c.CustomerName)
                .Select(c => new CustomerOrderSummaryViewModel
                {
                    CustomerId = c.CustomerId,
                    CustomerName = c.CustomerName,
                    ContactNumber = c.ContactNumber,
                    ContactAddress = c.ContactAddress,

                    // Total orders by this customer
                    TotalOrders = _context.Orders.Count(o => o.CustomerId == c.CustomerId),

                    // Total spent by this customer
                    TotalSpent = _context.Orders
                        .Where(o => o.CustomerId == c.CustomerId)
                        .Sum(o => (decimal?)o.TotalAmount) ?? 0m,

                    // Last order date by this customer
                    LastOrderDate = _context.Orders
                        .Where(o => o.CustomerId == c.CustomerId)
                        .Max(o => (DateTime?)o.OrderDate)
                })
                .ToListAsync();

            // Model is never null, so Model.Any() in the view will not crash
            return View(model);
        }

        // POST: Order/CustomerSummary
        [HttpPost]
        public IActionResult CustomerSummary(int CustomerId)
        {
            // Your details action signature is CustomerOrderDetails(int id),
            // so pass route value as "id"
            return RedirectToAction("CustomerOrderDetails", new { id = CustomerId });
        }

        // GET: Order/CustomerOrderDetails/5
        public async Task<IActionResult> CustomerOrderDetails(int id)
        {
            try
            {
                var parameter = new SqlParameter("@CustomerId", id);

                var results = await _context.Database
                    .SqlQueryRaw<SP_CustomerOrderSummary>("EXEC GetCustomerOrderSummary @CustomerId", parameter)
                    .ToListAsync();

                var viewModel = new CustomerOrderSummaryViewModel();

                if (results.Count > 0)
                {
                    var firstRow = results[0];
                    viewModel.CustomerId = firstRow.CustomerId;
                    viewModel.CustomerName = firstRow.CustomerName ?? string.Empty;
                    viewModel.ContactNumber = firstRow.ContactNumber;
                    viewModel.ContactAddress = firstRow.ContactAddress;
                    viewModel.TotalOrders = firstRow.TotalOrders;
                    viewModel.TotalSpent = firstRow.TotalSpent ?? 0;
                    viewModel.LastOrderDate = firstRow.LastOrderDate;

                    viewModel.Orders = results
                        .Where(r => r.OrderId.HasValue)
                        .Select(r => new OrderSummaryVM
                        {
                            OrderId = r.OrderId!.Value,
                            OrderDate = r.OrderDate!.Value,
                            TotalAmount = r.OrderTotalAmount!.Value,
                            NumberOfItems = r.NumberOfItems!.Value
                        })
                        .DistinctBy(o => o.OrderId)
                        .ToList();

                    viewModel.OrderDetails = results
                        .Where(r => r.OrderDetailId.HasValue)
                        .Select(r => new OrderDetailSummaryVM
                        {
                            OrderId = r.Detail_OrderId!.Value,
                            OrderDetailId = r.OrderDetailId!.Value,
                            ProductName = r.ProductName ?? string.Empty,
                            CategoryName = r.CategoryName ?? string.Empty,
                            OrderQuantity = r.OrderQuantity!.Value,
                            OrderUnit = r.OrderUnit,
                            UnitPrice = r.UnitPrice!.Value,
                            Amount = r.DetailAmount!.Value,
                            CurrentStock = r.CurrentStock!.Value
                        })
                        .ToList();
                }

                var customer = await _context.Customers.FindAsync(id);
                if (customer != null)
                {
                    ViewBag.CustomerDisplayName = $"{customer.CustomerName} ({customer.ContactNumber})";
                }

                ViewBag.CustomerId = id;
                return View(viewModel);
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = "Error: " + ex.Message;
                return RedirectToAction(nameof(CustomerSummary));
            }
        }

        private class SP_CustomerOrderSummary
        {
            public int CustomerId { get; set; }
            public string? CustomerName { get; set; }
            public string? ContactNumber { get; set; }
            public string? ContactAddress { get; set; }
            public int TotalOrders { get; set; }
            public decimal? TotalSpent { get; set; }
            public DateTime? LastOrderDate { get; set; }
            public int? OrderId { get; set; }
            public DateTime? OrderDate { get; set; }
            public decimal? OrderTotalAmount { get; set; }
            public int? NumberOfItems { get; set; }
            public int? Detail_OrderId { get; set; }
            public int? OrderDetailId { get; set; }
            public string? ProductName { get; set; }
            public string? CategoryName { get; set; }
            public int? OrderQuantity { get; set; }
            public string? OrderUnit { get; set; }
            public decimal? UnitPrice { get; set; }
            public decimal? DetailAmount { get; set; }
            public int? CurrentStock { get; set; }
        }
    }
}
