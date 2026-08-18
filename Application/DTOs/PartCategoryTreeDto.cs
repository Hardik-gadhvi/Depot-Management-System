using System;
using System.Collections.Generic;

namespace Application.DTOs
{
    public class PartCategoryTreeDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = null!;

        /// <summary>
        /// Parts filed directly under this category, not counting sub-categories.
        ///
        /// Direct rather than rolled up because that is the figure the database can
        /// state without ambiguity; a total including descendants is the client
        /// adding up a tree it already has, and showing both only where they differ
        /// keeps the screen from asserting two numbers for one thing.
        /// </summary>
        public int PartCount { get; set; }

        public List<PartCategoryTreeDto> Children { get; set; } = new();
    }
}
