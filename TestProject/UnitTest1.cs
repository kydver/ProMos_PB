using NUnit.Framework;
using System;

namespace TestProject
{
    [TestFixture]
    public class WorkOrderTests
    {
        private WorkOrderService _service;

        [SetUp]
        public void Setup()
        {
            _service = new WorkOrderService();
        }

        [TestCase(8, 8, "Завершён")]
        [TestCase(6, 6, "В работе")]
        public void CompleteWorkOrder_UpdatesStatusAndHours(
            double actualHours,
            double expectedHours,
            string expectedStatus)
        {
            var order = new WorkOrder
            {
                Id = 1,
                PlannedHours = 8,
                ActualHours = 0,
                Status = "В работе"
            };

            var result = _service.CompleteWorkOrder(
                order,
                actualHours,
                "Работа выполнена"
            );

            Assert.That(result.ActualHours, Is.EqualTo(expectedHours));
            Assert.That(result.Status, Is.EqualTo(expectedStatus));
        }
    }

    public class WorkOrder
    {
        public int Id { get; set; }

        public double PlannedHours { get; set; }

        public double ActualHours { get; set; }

        public string Status { get; set; }

        public string Comment { get; set; }
    }

    public class WorkOrderService
    {
        public WorkOrder CompleteWorkOrder(
            WorkOrder order,
            double actualHours,
            string comment)
        {
            order.ActualHours = actualHours;
            order.Comment = comment;

            if (actualHours >= order.PlannedHours)
            {
                order.Status = "Завершён";
            }
            else
            {
                order.Status = "В работе";
            }

            return order;
        }
    }
}