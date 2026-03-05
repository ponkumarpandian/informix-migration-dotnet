-- =============================================================================
-- IBM Informix - Triggers & Advanced Stored Procedures
-- File: 04_triggers_and_advanced.sql
-- Description: Triggers wired to stored procedures, plus advanced SPs
--              (recursive hierarchy, bulk operations, data merge)
-- =============================================================================


-- ============================================================================
-- SECTION A: TRIGGERS
-- ============================================================================

-- -----------------------------------------------------------------------------
-- Trigger 1: Auto-audit INSERT on customers table
-- -----------------------------------------------------------------------------
CREATE TRIGGER trg_customers_insert
    INSERT ON customers
    REFERENCING NEW AS n
    FOR EACH ROW (
        EXECUTE PROCEDURE sp_audit_insert(
            'customers',
            n.customer_id,
            n.first_name || ' ' || n.last_name || ' | ' || n.email
        )
    );

-- The procedure called by the trigger above
CREATE PROCEDURE sp_audit_insert(
    p_table_name    VARCHAR(50),
    p_record_id     INTEGER,
    p_new_value     VARCHAR(2000)
)
    INSERT INTO audit_log (table_name, record_id, action, new_value, changed_by)
    VALUES (p_table_name, p_record_id, 'INSERT', p_new_value, USER);
END PROCEDURE;


-- -----------------------------------------------------------------------------
-- Trigger 2: Prevent deleting active customers (row-level guard)
-- -----------------------------------------------------------------------------
CREATE TRIGGER trg_customers_delete
    DELETE ON customers
    REFERENCING OLD AS o
    FOR EACH ROW (
        EXECUTE PROCEDURE sp_guard_customer_delete(o.customer_id, o.status)
    );

CREATE PROCEDURE sp_guard_customer_delete(
    p_customer_id   INTEGER,
    p_status        CHAR(1)
)
    DEFINE v_open_orders INTEGER;

    IF p_status = 'A' THEN
        RAISE EXCEPTION -746, 0,
            'Cannot delete an active customer. Set status to Inactive first.';
    END IF

    SELECT COUNT(*) INTO v_open_orders
    FROM orders
    WHERE customer_id = p_customer_id
      AND status NOT IN ('CANCELLED', 'DELIVERED');

    IF v_open_orders > 0 THEN
        RAISE EXCEPTION -746, 0,
            'Cannot delete customer with open orders.';
    END IF
END PROCEDURE;


-- -----------------------------------------------------------------------------
-- Trigger 3: Auto-update order status to PROCESSING when all items are confirmed
-- (statement-level trigger example)
-- -----------------------------------------------------------------------------
CREATE TRIGGER trg_order_items_after_insert
    INSERT ON order_items
    FOR EACH STATEMENT (
        EXECUTE PROCEDURE sp_sync_order_status()
    );

CREATE PROCEDURE sp_sync_order_status()
    -- Mark orders PROCESSING if they have at least 1 item and are still PENDING
    UPDATE orders
    SET    status = 'PROCESSING'
    WHERE  status = 'PENDING'
      AND  order_id IN (
               SELECT DISTINCT order_id FROM order_items
           );
END PROCEDURE;


-- ============================================================================
-- SECTION B: ADVANCED STORED PROCEDURES
-- ============================================================================

-- -----------------------------------------------------------------------------
-- SP 15: Get Category Hierarchy (simulated recursive traversal)
-- IBM Informix does not natively support recursive CTEs in older versions,
-- so this uses an iterative approach with a temp table.
-- Demonstrates: iterative hierarchy traversal, temp tables, dynamic depth
-- -----------------------------------------------------------------------------
CREATE PROCEDURE sp_get_category_tree(p_root_id INTEGER)
    RETURNING INTEGER, INTEGER, VARCHAR(100), INTEGER;  -- id, parent_id, name, depth

    DEFINE v_cat_id     INTEGER;
    DEFINE v_parent_id  INTEGER;
    DEFINE v_cat_name   VARCHAR(100);
    DEFINE v_depth      INTEGER;
    DEFINE v_found      INTEGER;

    -- Temp table: pending nodes to process
    CREATE TEMP TABLE tmp_cat_queue (
        category_id INTEGER,
        depth       INTEGER
    ) WITH NO LOG;

    -- Temp table: results
    CREATE TEMP TABLE tmp_cat_result (
        category_id INTEGER,
        parent_id   INTEGER,
        cat_name    VARCHAR(100),
        depth       INTEGER
    ) WITH NO LOG;

    -- Seed with root
    INSERT INTO tmp_cat_queue VALUES (p_root_id, 0);

    -- Process level by level (BFS)
    LET v_found = 1;
    WHILE v_found > 0

        LET v_found = 0;

        FOREACH
            SELECT q.category_id, q.depth
            INTO   v_cat_id, v_depth
            FROM   tmp_cat_queue q

            -- Add to results
            SELECT parent_id, category_name
            INTO   v_parent_id, v_cat_name
            FROM   categories
            WHERE  category_id = v_cat_id;

            IF SQLCODE = 0 THEN
                INSERT INTO tmp_cat_result
                VALUES (v_cat_id, v_parent_id, v_cat_name, v_depth);

                -- Enqueue children
                INSERT INTO tmp_cat_queue
                SELECT category_id, v_depth + 1
                FROM   categories
                WHERE  parent_id = v_cat_id;

                LET v_found = DBINFO('sqlca.sqlerrd2');
            END IF

            -- Remove processed node
            DELETE FROM tmp_cat_queue
            WHERE category_id = v_cat_id;

        END FOREACH

    END WHILE

    FOREACH
        SELECT category_id, parent_id, cat_name, depth
        INTO   v_cat_id, v_parent_id, v_cat_name, v_depth
        FROM   tmp_cat_result
        ORDER BY depth, category_id

        RETURN v_cat_id, v_parent_id, v_cat_name, v_depth WITH RESUME;
    END FOREACH

    DROP TABLE tmp_cat_queue;
    DROP TABLE tmp_cat_result;

END PROCEDURE;


-- -----------------------------------------------------------------------------
-- SP 16: Bulk Price Update with Category-Level Rules
-- Demonstrates: percentage increase/decrease with floor/ceiling guards,
--               batch processing across product and category hierarchies
-- -----------------------------------------------------------------------------
CREATE PROCEDURE sp_bulk_price_update(
    p_category_id   INTEGER,
    p_pct_change    DECIMAL(5,2),   -- positive = increase, negative = decrease
    p_min_price     DECIMAL(12,2),
    p_max_price     DECIMAL(12,2),
    p_changed_by    VARCHAR(50)
)
RETURNING INTEGER, INTEGER, INTEGER;  -- total, updated, skipped

    DEFINE v_product_id     INTEGER;
    DEFINE v_old_price      DECIMAL(12,2);
    DEFINE v_new_price      DECIMAL(12,2);
    DEFINE v_total          INTEGER;
    DEFINE v_updated        INTEGER;
    DEFINE v_skipped        INTEGER;

    LET v_total   = 0;
    LET v_updated = 0;
    LET v_skipped = 0;

    BEGIN WORK;

        FOREACH
            SELECT p.product_id, p.unit_price
            INTO   v_product_id, v_old_price
            FROM   products p
            WHERE  p.category_id = p_category_id
              AND  p.status = 'A'

            LET v_total   = v_total + 1;
            LET v_new_price = v_old_price * (1 + p_pct_change / 100.0);

            -- Apply floor/ceiling guards
            IF v_new_price < p_min_price THEN
                LET v_new_price = p_min_price;
            END IF
            IF v_new_price > p_max_price THEN
                LET v_new_price = p_max_price;
            END IF

            -- Round to 2 decimal places
            LET v_new_price = ROUND(v_new_price, 2);

            IF v_new_price = v_old_price THEN
                LET v_skipped = v_skipped + 1;
            ELSE
                UPDATE products
                SET    unit_price = v_new_price
                WHERE  product_id = v_product_id;

                INSERT INTO audit_log (table_name, record_id, action,
                                       old_value, new_value, changed_by)
                VALUES ('products', v_product_id, 'UPDATE',
                        'unit_price=' || v_old_price,
                        'unit_price=' || v_new_price,
                        p_changed_by);

                LET v_updated = v_updated + 1;
            END IF

        END FOREACH

    COMMIT WORK;

    RETURN v_total, v_updated, v_skipped;

END PROCEDURE;


-- -----------------------------------------------------------------------------
-- SP 17: Low Stock Alert Report
-- Demonstrates: multi-table join, aggregation, threshold comparison,
--               returning calculated fields including days-of-stock estimate
-- -----------------------------------------------------------------------------
CREATE PROCEDURE sp_low_stock_report(p_warehouse VARCHAR(10) DEFAULT NULL)
    RETURNING INTEGER, VARCHAR(20), VARCHAR(200), VARCHAR(10),
              INTEGER, INTEGER, INTEGER, DECIMAL(8,1);

    DEFINE v_product_id     INTEGER;
    DEFINE v_product_code   VARCHAR(20);
    DEFINE v_product_name   VARCHAR(200);
    DEFINE v_warehouse      VARCHAR(10);
    DEFINE v_on_hand        INTEGER;
    DEFINE v_reorder_lvl    INTEGER;
    DEFINE v_shortfall      INTEGER;
    DEFINE v_avg_daily_qty  DECIMAL(8,1);
    DEFINE v_days_of_stock  DECIMAL(8,1);
    DEFINE v_sold_30d       INTEGER;

    FOREACH
        SELECT
            p.product_id,
            p.product_code,
            p.product_name,
            i.warehouse_code,
            i.quantity_on_hand,
            p.reorder_level,
            p.reorder_level - i.quantity_on_hand              AS shortfall,
            NVL(SUM(oi.quantity), 0)                           AS sold_30d
        INTO
            v_product_id, v_product_code, v_product_name,
            v_warehouse, v_on_hand, v_reorder_lvl, v_shortfall, v_sold_30d
        FROM
            inventory i
            JOIN products p ON p.product_id = i.product_id
            LEFT JOIN order_items oi ON oi.product_id = i.product_id
                AND oi.warehouse_code = i.warehouse_code
            LEFT JOIN orders o ON o.order_id = oi.order_id
                AND o.order_date >= CURRENT - 30 UNITS DAY
                AND o.status <> 'CANCELLED'
        WHERE
            i.quantity_on_hand <= p.reorder_level
          AND p.status = 'A'
          AND (p_warehouse IS NULL OR i.warehouse_code = p_warehouse)
        GROUP BY
            p.product_id, p.product_code, p.product_name,
            i.warehouse_code, i.quantity_on_hand, p.reorder_level
        ORDER BY
            shortfall DESC, p.product_code

        -- Calculate average daily usage and days-of-stock remaining
        LET v_avg_daily_qty = v_sold_30d / 30.0;

        IF v_avg_daily_qty > 0 THEN
            LET v_days_of_stock = v_on_hand / v_avg_daily_qty;
        ELSE
            LET v_days_of_stock = 999.9;  -- No recent sales = no burndown
        END IF

        RETURN v_product_id, v_product_code, v_product_name,
               v_warehouse, v_on_hand, v_reorder_lvl,
               v_shortfall, v_days_of_stock
        WITH RESUME;

    END FOREACH

END PROCEDURE;


-- -----------------------------------------------------------------------------
-- SP 18: Merge / Consolidate Duplicate Customers
-- Demonstrates: complex data migration between tables, cascade update,
--               multi-table cross-reference update with full audit trail
-- This would be used when two customer records are found to be duplicates
-- -----------------------------------------------------------------------------
CREATE PROCEDURE sp_merge_customers(
    p_keep_id       INTEGER,   -- customer to KEEP
    p_merge_id      INTEGER,   -- customer to MERGE (will be deactivated)
    p_merged_by     VARCHAR(50)
)
RETURNING CHAR(1), VARCHAR(500);

    DEFINE v_keep_exists    INTEGER;
    DEFINE v_merge_exists   INTEGER;
    DEFINE v_orders_moved   INTEGER;
    DEFINE v_loyalty_keep   INTEGER;
    DEFINE v_loyalty_merge  INTEGER;
    DEFINE v_credit_keep    DECIMAL(12,2);
    DEFINE v_credit_merge   DECIMAL(12,2);
    DEFINE v_summary        VARCHAR(500);

    IF p_keep_id = p_merge_id THEN
        RETURN 'N', 'Source and target customer IDs cannot be the same.';
    END IF

    BEGIN WORK;

        -- Validate both customers exist and are not already merged
        SELECT COUNT(*) INTO v_keep_exists
        FROM   customers
        WHERE  customer_id = p_keep_id AND status <> 'I';

        SELECT COUNT(*) INTO v_merge_exists
        FROM   customers
        WHERE  customer_id = p_merge_id AND status = 'A';

        IF v_keep_exists = 0 THEN
            ROLLBACK WORK;
            RETURN 'N', 'Keep customer not found or already inactive.';
        END IF

        IF v_merge_exists = 0 THEN
            ROLLBACK WORK;
            RETURN 'N', 'Merge customer not found or already inactive.';
        END IF

        -- Read loyalty points and credit limits
        SELECT loyalty_points, credit_limit
        INTO   v_loyalty_keep, v_credit_keep
        FROM   customers
        WHERE  customer_id = p_keep_id;

        SELECT loyalty_points, credit_limit
        INTO   v_loyalty_merge, v_credit_merge
        FROM   customers
        WHERE  customer_id = p_merge_id;

        -- Reassign all orders from merge customer to keep customer
        UPDATE orders
        SET    customer_id = p_keep_id
        WHERE  customer_id = p_merge_id;

        LET v_orders_moved = DBINFO('sqlca.sqlerrd2');

        -- Reassign any sales references
        -- (sales link to orders; orders now point to keep_id, so no need to change sales)

        -- Merge loyalty points (keep the higher credit limit)
        UPDATE customers
        SET    loyalty_points = v_loyalty_keep + v_loyalty_merge,
               credit_limit   = CASE
                                    WHEN v_credit_merge > v_credit_keep
                                    THEN v_credit_merge
                                    ELSE v_credit_keep
                                 END
        WHERE  customer_id = p_keep_id;

        -- Deactivate the merged customer
        UPDATE customers
        SET    status = 'I'
        WHERE  customer_id = p_merge_id;

        -- Full audit trail
        INSERT INTO audit_log (table_name, record_id, action, old_value, new_value, changed_by)
        VALUES ('customers', p_merge_id, 'UPDATE',
                'status=A,loyalty=' || v_loyalty_merge,
                'MERGED_INTO=' || p_keep_id || ',status=I',
                p_merged_by);

        INSERT INTO audit_log (table_name, record_id, action, old_value, new_value, changed_by)
        VALUES ('customers', p_keep_id, 'UPDATE',
                'loyalty=' || v_loyalty_keep,
                'loyalty=' || (v_loyalty_keep + v_loyalty_merge)
                    || ',orders_absorbed=' || v_orders_moved,
                p_merged_by);

        LET v_summary = 'Merged customer ' || p_merge_id
                     || ' into ' || p_keep_id
                     || '. Orders moved: ' || v_orders_moved
                     || '. Combined loyalty pts: ' || (v_loyalty_keep + v_loyalty_merge);

    COMMIT WORK;

    RETURN 'Y', v_summary;

END PROCEDURE;
